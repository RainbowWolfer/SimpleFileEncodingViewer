using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Unicode;
using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;
using UtfUnknown;

namespace SimpleFileEncodingViewer.Services;

public sealed record EncodingResult(
	LocText DisplayName,
	string? EncodingName,
	double Confidence,
	bool HasBom,
	LocText Detail,
	LocText LineEnding = default,
	EncodingCategory EncodingKind = EncodingCategory.Normal,
	LineEndingCategory LineEndingKind = LineEndingCategory.None,
	bool IsBinary = false);

public static class EncodingDetector {
	private const int SampleSize = 64 * 1024;
	private const long SmallFileThresholdBytes = 10 * 1024;

	private static readonly FrozenSet<string> TextExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
		".cs", ".vb", ".fs", ".fsx", ".xaml", ".axaml",
		".c", ".h", ".cpp", ".hpp", ".cc", ".cxx", ".m", ".mm",
		".java", ".kt", ".kts", ".scala", ".groovy",
		".js", ".jsx", ".ts", ".tsx", ".mjs", ".cjs",
		".py", ".pyw", ".rb", ".go", ".rs", ".php", ".swift",
		".html", ".htm", ".css", ".scss", ".sass", ".less",
		".xml", ".xsl", ".xsd", ".svg", ".plist",
		".json", ".jsonc", ".json5", ".yml", ".yaml", ".toml",
		".md", ".mdc", ".markdown", ".txt", ".log", ".csv", ".tsv",
		".sql", ".ps1", ".psm1", ".psd1", ".bat", ".cmd", ".sh",
		".ini", ".cfg", ".conf", ".config", ".editorconfig", ".iss",
		".gitignore", ".gitattributes", ".dockerignore",
		".csproj", ".vbproj", ".fsproj", ".sln", ".slnx", ".props", ".targets", ".pubxml", ".tt",
		".resx", ".DotSettings", ".http", ".graphql", ".proto",
		".vue", ".svelte", ".razor", ".cshtml", ".aspx", ".ascx",
		".dockerfile", ".env", ".properties", ".gradle", ".cmake",
		".r", ".lua", ".pl", ".pm", ".dart", ".ex", ".exs", ".erl",
		".clj", ".cljs", ".edn", ".hs", ".elm", ".zig", ".nim"
	}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

	private static readonly FrozenSet<string> ExcludedBinaryExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
		".exe", ".dll", ".pdb", ".sys", ".drv", ".ocx", ".cpl",
		".so", ".dylib", ".a", ".lib", ".o", ".obj", ".bin",
		".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico", ".webp", ".tif", ".tiff", ".svgz",
		".mp3", ".mp4", ".avi", ".mkv", ".wav", ".flac", ".mov", ".wmv",
		".zip", ".7z", ".rar", ".gz", ".tar", ".bz2", ".xz", ".cab", ".iso",
		".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
		".ttf", ".otf", ".woff", ".woff2", ".eot",
		".class", ".jar", ".war", ".ear", ".nupkg", ".vsix",
		".db", ".sqlite", ".mdb", ".accdb",
		".pyd", ".node", ".wasm", ".dat", ".pak", ".cache"
	}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

	private static readonly FrozenSet<string> KnownTextFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
		"Dockerfile",
		"Makefile",
		"CMakeLists.txt",
		"LICENSE",
		"README"
	}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

	private static readonly (byte[] Bom, string Name)[] BomSignatures = [
		([0xEF, 0xBB, 0xBF], "UTF-8 BOM"),
		([0xFF, 0xFE, 0x00, 0x00], "UTF-32 LE"),
		([0x00, 0x00, 0xFE, 0xFF], "UTF-32 BE"),
		([0xFF, 0xFE], "UTF-16 LE"),
		([0xFE, 0xFF], "UTF-16 BE"),
	];

	private static readonly (string Display, string Name, int CodePage)[] ChineseCandidates = [
		("GBK", "GBK", 936),
		("GB2312", "GB2312", 936),
		("GB18030", "GB18030", 54936),
		("Big5", "Big5", 950),
	];

	public static bool IsKnownTextExtensionOrName(string path) {
		string name = Path.GetFileName(path);
		if (KnownTextFileNames.Contains(name)) {
			return true;
		}

		string ext = Path.GetExtension(path);
		return !string.IsNullOrEmpty(ext) && TextExtensions.Contains(ext);
	}

	public static bool IsLikelyTextFile(string path) {
		string ext = Path.GetExtension(path);

		if (!string.IsNullOrEmpty(ext) && ExcludedBinaryExtensions.Contains(ext)) {
			return false;
		}

		if (IsKnownTextExtensionOrName(path)) {
			return true;
		}

		try {
			FileInfo info = new(path);
			return info.Exists && info.Length <= SmallFileThresholdBytes;
		} catch (Exception ex) {
			Debug.WriteLine(ex);
			return false;
		}
	}

	public static EncodingResult Detect(string filePath, CancellationToken cancellationToken = default) {
		try {
			using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, SampleSize, FileOptions.SequentialScan);
			if (stream.Length == 0) {
				return new EncodingResult(
					LocText.Res(static () => Strings.DetEmptyFile),
					null,
					1.0,
					false,
					LocText.Res(static () => Strings.DetEmptyLen0),
					LocText.Res(static () => Strings.LineEndingNone),
					EncodingCategory.Warning,
					LineEndingCategory.None);
			}

			int chunkLength = (int)Math.Min(stream.Length, SampleSize);
			byte[] buffer = ArrayPool<byte>.Shared.Rent(SampleSize);
			try {
				int firstRead = ReadUpTo(stream, buffer, chunkLength);
				if (firstRead == 0) {
					return new EncodingResult(
						LocText.Res(static () => Strings.DetEmptyFile),
						null,
						1.0,
						false,
						LocText.Res(static () => Strings.DetEmptyUnreadable),
						LocText.Res(static () => Strings.LineEndingNone),
						EncodingCategory.Warning,
						LineEndingCategory.None);
				}

				bool hasMore = stream.Length > firstRead;
				ReadOnlySpan<byte> firstSpan = buffer.AsSpan(0, firstRead);
				string? bom = DetectBom(firstSpan);

				if (bom is not null) {
					(LocText bomLineEnding, LineEndingCategory bomLeKind) = ScanStreamLineEndings(stream, firstSpan, bom, buffer, hasMore, cancellationToken);
					return new EncodingResult(
						bom,
						bom,
						1.0,
						true,
						LocText.Res(static () => Strings.DetByBom),
						bomLineEnding,
						EncodingCategory.UnicodeBom,
						bomLeKind);
				}

				// Fast path for single-chunk files (<= 64 KB).
				if (!hasMore) {
					return DetectBuffer(buffer, firstRead, isTruncated: false);
				}

				// Large file (> 64 KB) without BOM:
				// If the first chunk is pure ASCII, stream-scan the rest so non-ASCII bytes or mixed line endings
				// appearing after byte 65536 are still detected accurately.
				LineEndingAccumulator singleByteLe = new();
				byte[]? sampleBuffer = null;
				int sampleLength = 0;
				bool sampleIsTruncated = false;

				if (!IsPureTextAscii(firstSpan)) {
					sampleBuffer = ArrayPool<byte>.Shared.Rent(firstRead);
					firstSpan.CopyTo(sampleBuffer);
					sampleLength = firstRead;
					sampleIsTruncated = true;
				}

				singleByteLe.ScanSingleByte(firstSpan);

				try {
					while (true) {
						cancellationToken.ThrowIfCancellationRequested();
						int n = ReadUpTo(stream, buffer, SampleSize);
						if (n == 0) {
							break;
						}

						ReadOnlySpan<byte> chunk = buffer.AsSpan(0, n);
						if (sampleBuffer is null && !IsPureTextAscii(chunk)) {
							sampleBuffer = ArrayPool<byte>.Shared.Rent(n);
							chunk.CopyTo(sampleBuffer);
							sampleLength = n;
							sampleIsTruncated = stream.Position < stream.Length;
						}

						singleByteLe.ScanSingleByte(chunk);

						// Early exit once both non-ASCII sample and Mixed line endings are known.
						if (sampleBuffer is not null && singleByteLe.IsMixed) {
							break;
						}
					}

					if (sampleBuffer is null) {
						(LocText asciiLe, LineEndingCategory asciiLeKind) = singleByteLe.FinalizeResult();
						return new EncodingResult(
							"ASCII",
							"ASCII",
							1.0,
							false,
							LocText.Res(static () => Strings.DetAscii),
							asciiLe,
							EncodingCategory.Normal,
							asciiLeKind);
					}

					EncodingResult detected = DetectEncodingOnly(sampleBuffer, sampleLength, sampleIsTruncated);
					if (IsWideEncoding(detected.EncodingName)) {
						// Re-scan from start with accurate UTF-16/UTF-32 stride.
						stream.Position = 0;
						int reRead = ReadUpTo(stream, buffer, SampleSize);
						(LocText wideLe, LineEndingCategory wideLeKind) = ScanStreamLineEndings(
							stream,
							buffer.AsSpan(0, reRead),
							detected.EncodingName,
							buffer,
							stream.Position < stream.Length,
							cancellationToken);
						return detected with { LineEnding = wideLe, LineEndingKind = wideLeKind };
					}

					(LocText fullLe, LineEndingCategory fullLeKind) = singleByteLe.FinalizeResult();
					return detected with { LineEnding = fullLe, LineEndingKind = fullLeKind };
				} finally {
					if (sampleBuffer is not null) {
						ArrayPool<byte>.Shared.Return(sampleBuffer);
					}
				}
			} finally {
				ArrayPool<byte>.Shared.Return(buffer);
			}
		} catch (OperationCanceledException) {
			throw;
		} catch (Exception ex) {
			Debug.WriteLine(ex);
			string message = ex.Message;
			return new EncodingResult(
				LocText.Res(static () => Strings.DetReadFailed),
				null,
				0,
				false,
				LocText.Literal(message),
				LocText.Empty,
				EncodingCategory.Error,
				LineEndingCategory.None);
		}
	}

	public static EncodingResult DetectBytes(ReadOnlySpan<byte> data, bool isTruncated = false) {
		if (data.IsEmpty) {
			return new EncodingResult(
				LocText.Res(static () => Strings.DetEmptyFile),
				null,
				1.0,
				false,
				LocText.Res(static () => Strings.DetEmptyLen0),
				LocText.Res(static () => Strings.LineEndingNone),
				EncodingCategory.Warning,
				LineEndingCategory.None);
		}

		byte[] rented = ArrayPool<byte>.Shared.Rent(data.Length);
		try {
			data.CopyTo(rented);
			return DetectBuffer(rented, data.Length, isTruncated);
		} finally {
			ArrayPool<byte>.Shared.Return(rented);
		}
	}

	private static int ReadUpTo(FileStream stream, byte[] buffer, int count) {
		int totalRead = 0;
		while (totalRead < count) {
			int n = stream.Read(buffer, totalRead, count - totalRead);
			if (n == 0) {
				break;
			}

			totalRead += n;
		}

		return totalRead;
	}

	private static (LocText Label, LineEndingCategory Kind) ScanStreamLineEndings(
		FileStream stream,
		ReadOnlySpan<byte> firstChunk,
		string? encodingName,
		byte[] buffer,
		bool hasMore,
		CancellationToken cancellationToken) {
		LineEndingAccumulator acc = new();
		acc.ScanChunk(firstChunk, encodingName);

		while (hasMore && !acc.IsMixed) {
			cancellationToken.ThrowIfCancellationRequested();
			int n = ReadUpTo(stream, buffer, SampleSize);
			if (n == 0) {
				break;
			}

			acc.ScanChunk(buffer.AsSpan(0, n), encodingName);
		}

		return acc.FinalizeResult();
	}

	private static EncodingResult DetectBuffer(byte[] buffer, int length, bool isTruncated) {
		ReadOnlySpan<byte> sample = buffer.AsSpan(0, length);

		string? bom = DetectBom(sample);
		if (bom is not null) {
			(LocText bomLe, LineEndingCategory bomLeKind) = DetectLineEndingWithCategory(sample, bom);
			return new EncodingResult(
				bom,
				bom,
				1.0,
				true,
				LocText.Res(static () => Strings.DetByBom),
				bomLe,
				EncodingCategory.UnicodeBom,
				bomLeKind);
		}

		if (IsPureTextAscii(sample)) {
			(LocText asciiLe, LineEndingCategory asciiLeKind) = DetectLineEndingWithCategory(sample, null);
			return new EncodingResult(
				"ASCII",
				"ASCII",
				1.0,
				false,
				LocText.Res(static () => Strings.DetAscii),
				asciiLe,
				EncodingCategory.Normal,
				asciiLeKind);
		}

		EncodingResult encodingOnly = DetectEncodingOnly(buffer, length, isTruncated);
		if (encodingOnly.IsBinary) {
			return encodingOnly;
		}

		// Compute line endings AFTER encoding detection so UTF-16/UTF-32 without BOM use native code unit stride.
		(LocText lineEnding, LineEndingCategory leKind) = DetectLineEndingWithCategory(sample, encodingOnly.EncodingName);
		return encodingOnly with { LineEnding = lineEnding, LineEndingKind = leKind };
	}

	private static EncodingResult DetectEncodingOnly(byte[] buffer, int length, bool isTruncated) {
		ReadOnlySpan<byte> sample = buffer.AsSpan(0, length);

		// Quick heuristic for UTF-16 without BOM before binary NUL check.
		string? wideNoBom = DetectWideEncodingWithoutBom(sample);
		if (wideNoBom is not null) {
			return new EncodingResult(
				wideNoBom,
				wideNoBom,
				0.95,
				false,
				LocText.Res(() => Loc.Format(Strings.DetHeuristic, 0.95)),
				LocText.Empty,
				EncodingCategory.UnicodeBom);
		}

		// Filter out binary files containing NUL bytes (non-UTF-16/UTF-32).
		if (ContainsBinaryNulBytes(sample)) {
			return new EncodingResult(
				LocText.Res(static () => Strings.DetBinary),
				null,
				1.0,
				false,
				LocText.Res(static () => Strings.DetBinaryDetail),
				LocText.Res(static () => Strings.LineEndingNone),
				EncodingCategory.Warning,
				LineEndingCategory.None,
				IsBinary: true);
		}

		EncodingResult? chineseFallback = TryChineseFallbacks(sample);
		DetectionResult detection = CharsetDetector.DetectFromBytes(buffer, 0, length);
		DetectionDetail? best = detection.Detected;

		if (best?.EncodingName is null) {
			return chineseFallback
				?? new EncodingResult(
					LocText.Res(static () => Strings.DetUnknown),
					null,
					0,
					false,
					LocText.Res(static () => Strings.DetUnknownDetail),
					LocText.Empty,
					EncodingCategory.Error);
		}

		string display = NormalizeEncodingName(best.EncodingName, best.Encoding);
		double confidence = best.Confidence;

		if (display == "UTF-8") {
			if (IsValidUtf8Sample(sample, isTruncated)) {
				return new EncodingResult(
					"UTF-8",
					"UTF-8",
					confidence,
					false,
					LocText.Res(() => Loc.Format(Strings.DetHeuristic, confidence)),
					LocText.Empty,
					EncodingCategory.Normal);
			}

			return chineseFallback
				?? new EncodingResult(
					LocText.Res(static () => Strings.DetUnknown),
					null,
					0,
					false,
					LocText.Res(static () => Strings.DetInvalidUtf8),
					LocText.Empty,
					EncodingCategory.Error);
		}

		if (display is "GB18030" or "GBK" or "GB2312") {
			return RefineChineseFamily(sample, confidence)
				?? chineseFallback
				?? new EncodingResult(
					display,
					display,
					confidence,
					false,
					LocText.Res(() => Loc.Format(Strings.DetHeuristic, confidence)),
					LocText.Empty,
					EncodingCategory.Legacy);
		}

		if (chineseFallback is not null) {
			bool preferChinese = !IsCommonTextEncoding(display) || confidence < chineseFallback.Confidence;
			if (preferChinese) {
				LocText baseDetail = chineseFallback.Detail;
				return chineseFallback with {
					Detail = LocText.Res(() => Loc.Format(Strings.DetOverride, baseDetail.Resolve(), display, confidence))
				};
			}
		}

		return new EncodingResult(
			display,
			display,
			confidence,
			false,
			LocText.Res(() => Loc.Format(Strings.DetHeuristic, confidence)),
			LocText.Empty,
			ClassifyEncodingCategory(display));
	}

	private static bool IsPureTextAscii(ReadOnlySpan<byte> data) =>
		Ascii.IsValid(data) && data.IndexOf((byte)0x00) < 0;

	private static bool IsWideEncoding(string? encodingName) =>
		encodingName is "UTF-16 LE" or "UTF-16 BE" or "UTF-32 LE" or "UTF-32 BE";

	private static EncodingCategory ClassifyEncodingCategory(string display) =>
		display switch {
			"ASCII" or "UTF-8" => EncodingCategory.Normal,
			"UTF-8 BOM" or "UTF-16 LE" or "UTF-16 BE" or "UTF-32 LE" or "UTF-32 BE" => EncodingCategory.UnicodeBom,
			_ => EncodingCategory.Legacy
		};

	private static string? DetectWideEncodingWithoutBom(ReadOnlySpan<byte> data) {
		if (data.Length < 4 || (data.Length % 2) != 0) {
			return null;
		}

		int inspectLen = Math.Min(data.Length, 4096) & ~1;
		int pairs = inspectLen / 2;
		int evenZero = 0;
		int oddZero = 0;
		int leAsciiPrintable = 0;
		int beAsciiPrintable = 0;

		for (int i = 0; i < inspectLen; i += 2) {
			byte b0 = data[i];
			byte b1 = data[i + 1];
			if (b0 == 0) {
				evenZero++;
				if (IsPrintableAsciiOrWhitespace(b1)) {
					beAsciiPrintable++;
				}
			}

			if (b1 == 0) {
				oddZero++;
				if (IsPrintableAsciiOrWhitespace(b0)) {
					leAsciiPrintable++;
				}
			}
		}

		if (oddZero >= pairs * 0.6 && evenZero < pairs * 0.05 && leAsciiPrintable >= oddZero * 0.85) {
			return "UTF-16 LE";
		}

		if (evenZero >= pairs * 0.6 && oddZero < pairs * 0.05 && beAsciiPrintable >= evenZero * 0.85) {
			return "UTF-16 BE";
		}

		return null;
	}

	private static bool IsPrintableAsciiOrWhitespace(byte b) =>
		b is (>= 0x20 and <= 0x7E) or 0x09 or 0x0A or 0x0D;

	private static bool ContainsBinaryNulBytes(ReadOnlySpan<byte> data) {
		int inspectLen = Math.Min(data.Length, 8192);
		return data[..inspectLen].IndexOf((byte)0x00) >= 0;
	}

	public static LocText DetectLineEnding(ReadOnlySpan<byte> data, string? encodingName = null) =>
		DetectLineEndingWithCategory(data, encodingName).Label;

	private static (LocText Label, LineEndingCategory Kind) DetectLineEndingWithCategory(
		ReadOnlySpan<byte> data, string? encodingName) {
		LineEndingAccumulator acc = new();
		acc.ScanChunk(data, encodingName);
		return acc.FinalizeResult();
	}

	private static string? DetectBom(ReadOnlySpan<byte> data) {
		foreach ((byte[] bom, string name) in BomSignatures) {
			if (data.Length >= bom.Length && data[..bom.Length].SequenceEqual(bom)) {
				return name;
			}
		}

		return null;
	}

	private static bool IsValidUtf8Sample(ReadOnlySpan<byte> data, bool isTruncated) {
		if (Utf8.IsValid(data)) {
			return true;
		}

		if (!isTruncated || data.Length <= 3) {
			return false;
		}

		// A 64 KB sample may slice across a trailing multi-byte UTF-8 sequence.
		for (int trim = 1; trim <= 3; trim++) {
			byte candidate = data[^trim];
			if ((candidate & 0xC0) != 0x80) {
				int expectedLen = GetUtf8LeadLength(candidate);
				return expectedLen > trim && Utf8.IsValid(data[..^trim]);
			}
		}

		return false;
	}

	private static int GetUtf8LeadLength(byte lead) {
		if ((lead & 0xE0) == 0xC0) {
			return 2;
		}

		if ((lead & 0xF0) == 0xE0) {
			return 3;
		}

		if ((lead & 0xF8) == 0xF0) {
			return 4;
		}

		return 0;
	}

	private static string NormalizeEncodingName(string name, Encoding? encoding) {
		string key = name.Trim().ToLowerInvariant().Replace("_", "-").Replace(" ", "");

		return key switch {
			"utf-8" or "utf8" => "UTF-8",
			"utf-8-bom" or "utf8bom" => "UTF-8 BOM",
			"utf-16le" or "utf-16" => "UTF-16 LE",
			"utf-16be" => "UTF-16 BE",
			"utf-32le" or "utf-32" => "UTF-32 LE",
			"utf-32be" => "UTF-32 BE",
			"ascii" or "us-ascii" => "ASCII",
			"gb18030" => "GB18030",
			"gbk" or "cp936" or "windows-936" => "GBK",
			"gb2312" or "euc-cn" or "hz-gb-2312" => "GB2312",
			"big5" or "big-5" or "cn-big5" or "x-x-big5" => "Big5",
			"shift-jis" or "sjis" or "windows-31j" => "Shift_JIS",
			"euc-jp" => "EUC-JP",
			"euc-kr" => "EUC-KR",
			"iso-2022-cn" => "ISO-2022-CN",
			"iso-2022-jp" => "ISO-2022-JP",
			"iso-8859-1" or "latin1" => "ISO-8859-1",
			"windows-1252" => "Windows-1252",
			_ => encoding?.WebName.ToUpperInvariant() ?? name.ToUpperInvariant()
		};
	}

	private static bool IsCommonTextEncoding(string display) =>
		display is "UTF-8" or "UTF-8 BOM" or "UTF-16 LE" or "UTF-16 BE" or "UTF-32 LE" or "UTF-32 BE"
			or "GB18030" or "GBK" or "GB2312" or "Big5"
			or "Shift_JIS" or "EUC-JP" or "EUC-KR"
			or "ISO-8859-1" or "Windows-1252" or "ASCII";

	private static EncodingResult? RefineChineseFamily(ReadOnlySpan<byte> sample, double confidence) {
		if (ContainsGb18030OnlySequences(sample)) {
			return new EncodingResult(
				"GB18030",
				"GB18030",
				Math.Max(confidence, 0.9),
				false,
				LocText.Res(static () => Strings.DetGb18030Four),
				LocText.Empty,
				EncodingCategory.Legacy);
		}

		Encoding? gbk = GetEncodingOrNull("GBK") ?? GetEncodingOrNull(936);
		if (gbk is not null && LooksLikeValidEncoding(sample, gbk)) {
			if (LooksLikeValidGb2312(sample) && !ContainsGbkOnlyBytes(sample)) {
				return new EncodingResult(
					"GB2312",
					"GB2312",
					Math.Max(confidence, 0.85),
					false,
					LocText.Res(static () => Strings.DetGb2312),
					LocText.Empty,
					EncodingCategory.Legacy);
			}

			return new EncodingResult(
				"GBK",
				"GBK",
				Math.Max(confidence, 0.9),
				false,
				LocText.Res(static () => Strings.DetGbk),
				LocText.Empty,
				EncodingCategory.Legacy);
		}

		return new EncodingResult(
			"GB18030",
			"GB18030",
			confidence,
			false,
			LocText.Res(() => Loc.Format(Strings.DetHeuristic, confidence)),
			LocText.Empty,
			EncodingCategory.Legacy);
	}

	private static EncodingResult? TryChineseFallbacks(ReadOnlySpan<byte> sample) {
		EncodingResult? best = null;
		double bestScore = double.MinValue;

		foreach ((string display, string name, int codePage) in ChineseCandidates) {
			Encoding? encoding = GetEncodingOrNull(name) ?? GetEncodingOrNull(codePage);
			if (encoding is null || !LooksLikeValidEncoding(sample, encoding)) {
				continue;
			}

			if (display == "GB2312" && (!LooksLikeValidGb2312(sample) || ContainsGbkOnlyBytes(sample))) {
				continue;
			}

			if (display == "GB18030" && !ContainsGb18030OnlySequences(sample)) {
				continue;
			}

			double score = ScoreDecodedText(encoding.GetString(sample));
			if (display == "GBK") {
				score += 8;
			}

			if (score > bestScore) {
				bestScore = score;
				best = new EncodingResult(
					display,
					display,
					Math.Clamp(0.6 + (score / 180.0), 0.6, 0.95),
					false,
					LocText.Res(static () => Strings.DetChineseFallback),
					LocText.Empty,
					EncodingCategory.Legacy);
			}
		}

		return best;
	}

	private static Encoding? GetEncodingOrNull(int codePage) {
		try {
			return Encoding.GetEncoding(codePage);
		} catch (Exception ex) {
			Debug.WriteLine(ex);
			return null;
		}
	}

	private static Encoding? GetEncodingOrNull(string name) {
		try {
			return Encoding.GetEncoding(name);
		} catch (Exception ex) {
			Debug.WriteLine(ex);
			return null;
		}
	}

	private static bool ContainsGbkOnlyBytes(ReadOnlySpan<byte> buffer) {
		for (int i = 0; i < buffer.Length; i++) {
			byte b = buffer[i];
			if (b <= 0x7F) {
				continue;
			}

			if (i + 1 >= buffer.Length) {
				return false;
			}

			byte trail = buffer[i + 1];
			if (b is >= 0x81 and <= 0xFE && trail is (>= 0x40 and <= 0x7E) or (>= 0x80 and <= 0xA0)) {
				return true;
			}

			i++;
		}

		return false;
	}

	private static bool LooksLikeValidEncoding(ReadOnlySpan<byte> buffer, Encoding encoding) {
		try {
			Decoder decoder = encoding.GetDecoder();
			decoder.Fallback = DecoderFallback.ExceptionFallback;
			int charCount = decoder.GetCharCount(buffer, flush: true);
			char[] chars = ArrayPool<char>.Shared.Rent(charCount);
			try {
				int written = decoder.GetChars(buffer, chars, flush: true);
				int weird = 0;
				for (int i = 0; i < written; i++) {
					char c = chars[i];
					if (c == '\uFFFD' || (char.IsControl(c) && c is not ('\r' or '\n' or '\t'))) {
						weird++;
					}
				}

				return weird < Math.Max(3, written / 50);
			} finally {
				ArrayPool<char>.Shared.Return(chars);
			}
		} catch {
			return false;
		}
	}

	private static bool LooksLikeValidGb2312(ReadOnlySpan<byte> buffer) {
		for (int i = 0; i < buffer.Length; i++) {
			byte b = buffer[i];
			if (b <= 0x7F) {
				continue;
			}

			if (i + 1 >= buffer.Length) {
				return false;
			}

			byte trail = buffer[i + 1];
			if (b is < 0xA1 or > 0xFE || trail is < 0xA1 or > 0xFE) {
				return false;
			}

			i++;
		}

		return true;
	}

	private static bool ContainsGb18030OnlySequences(ReadOnlySpan<byte> buffer) {
		for (int i = 0; i < buffer.Length - 3; i++) {
			if (buffer[i] is >= 0x81 and <= 0xFE &&
				buffer[i + 1] is >= 0x30 and <= 0x39 &&
				buffer[i + 2] is >= 0x81 and <= 0xFE &&
				buffer[i + 3] is >= 0x30 and <= 0x39) {
				return true;
			}
		}

		return false;
	}

	private static double ScoreDecodedText(ReadOnlySpan<char> text) {
		double score = 0.0;
		foreach (char c in text) {
			if (c is >= '\u4E00' and <= '\u9FFF') {
				score += 2;
			} else if (char.IsLetterOrDigit(c) || char.IsWhiteSpace(c) || ".,;:!?()[]{}<>/\\-_+=*@#$%^&|\"'`~".Contains(c)) {
				score += 0.2;
			} else if (c == '\uFFFD' || (char.IsControl(c) && c is not ('\r' or '\n' or '\t'))) {
				score -= 5;
			}
		}

		return score;
	}

	private struct LineEndingAccumulator {
		private bool _hasCrlf;
		private bool _hasLf;
		private bool _hasCr;
		private bool _pendingCr;

		public readonly bool IsMixed => ((_hasCrlf ? 1 : 0) + (_hasLf ? 1 : 0) + (_hasCr ? 1 : 0)) > 1;

		public void ScanChunk(ReadOnlySpan<byte> data, string? encodingName) {
			switch (encodingName) {
				case "UTF-16 LE":
					ScanUtf16(data, isBigEndian: false);
					break;
				case "UTF-16 BE":
					ScanUtf16(data, isBigEndian: true);
					break;
				case "UTF-32 LE":
					ScanUtf32(data, isBigEndian: false);
					break;
				case "UTF-32 BE":
					ScanUtf32(data, isBigEndian: true);
					break;
				default:
					ScanSingleByte(data);
					break;
			}
		}

		public void ScanSingleByte(ReadOnlySpan<byte> data) {
			int i = 0;
			if (_pendingCr && !data.IsEmpty) {
				if (data[0] == 0x0A) {
					_hasCrlf = true;
					i = 1;
				} else {
					_hasCr = true;
				}

				_pendingCr = false;
			}

			for (; i < data.Length; i++) {
				byte b = data[i];
				if (b == 0x0D) {
					if (i + 1 < data.Length) {
						if (data[i + 1] == 0x0A) {
							_hasCrlf = true;
							i++;
						} else {
							_hasCr = true;
						}
					} else {
						_pendingCr = true;
					}
				} else if (b == 0x0A) {
					_hasLf = true;
				}
			}
		}

		private void ScanUtf16(ReadOnlySpan<byte> data, bool isBigEndian) {
			int i = 0;
			if (_pendingCr && data.Length >= 2) {
				ushort first = isBigEndian
					? BinaryPrimitives.ReadUInt16BigEndian(data.Slice(0, 2))
					: BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(0, 2));
				if (first == '\n') {
					_hasCrlf = true;
					i = 2;
				} else {
					_hasCr = true;
				}

				_pendingCr = false;
			}

			for (; i + 1 < data.Length; i += 2) {
				ushort unit = isBigEndian
					? BinaryPrimitives.ReadUInt16BigEndian(data.Slice(i, 2))
					: BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(i, 2));

				if (unit == '\r') {
					if (i + 3 < data.Length) {
						ushort next = isBigEndian
							? BinaryPrimitives.ReadUInt16BigEndian(data.Slice(i + 2, 2))
							: BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(i + 2, 2));
						if (next == '\n') {
							_hasCrlf = true;
							i += 2;
						} else {
							_hasCr = true;
						}
					} else {
						_pendingCr = true;
					}
				} else if (unit == '\n') {
					_hasLf = true;
				}
			}
		}

		private void ScanUtf32(ReadOnlySpan<byte> data, bool isBigEndian) {
			int i = 0;
			if (_pendingCr && data.Length >= 4) {
				uint first = isBigEndian
					? BinaryPrimitives.ReadUInt32BigEndian(data.Slice(0, 4))
					: BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0, 4));
				if (first == '\n') {
					_hasCrlf = true;
					i = 4;
				} else {
					_hasCr = true;
				}

				_pendingCr = false;
			}

			for (; i + 3 < data.Length; i += 4) {
				uint unit = isBigEndian
					? BinaryPrimitives.ReadUInt32BigEndian(data.Slice(i, 4))
					: BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(i, 4));

				if (unit == '\r') {
					if (i + 7 < data.Length) {
						uint next = isBigEndian
							? BinaryPrimitives.ReadUInt32BigEndian(data.Slice(i + 4, 4))
							: BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(i + 4, 4));
						if (next == '\n') {
							_hasCrlf = true;
							i += 4;
						} else {
							_hasCr = true;
						}
					} else {
						_pendingCr = true;
					}
				} else if (unit == '\n') {
					_hasLf = true;
				}
			}
		}

		public (LocText Label, LineEndingCategory Kind) FinalizeResult() {
			if (_pendingCr) {
				_hasCr = true;
				_pendingCr = false;
			}

			int kinds = (_hasCrlf ? 1 : 0) + (_hasLf ? 1 : 0) + (_hasCr ? 1 : 0);
			if (kinds == 0) {
				return (LocText.Res(static () => Strings.LineEndingNone), LineEndingCategory.None);
			}

			if (kinds > 1) {
				return (LocText.Res(static () => Strings.LineEndingMixed), LineEndingCategory.Warning);
			}

			if (_hasCrlf) {
				return ("CRLF", LineEndingCategory.Normal);
			}

			return _hasLf
				? ("LF", LineEndingCategory.Normal)
				: ("CR", LineEndingCategory.Normal);
		}
	}
}
