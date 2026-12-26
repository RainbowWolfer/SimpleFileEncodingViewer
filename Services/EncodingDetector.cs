using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Unicode;
using SimpleFileEncodingViewer.Localization;
using UtfUnknown;

namespace SimpleFileEncodingViewer.Services;

public sealed record EncodingResult(
	LocText DisplayName,
	string? EncodingName,
	double Confidence,
	bool HasBom,
	LocText Detail,
	LocText LineEnding = default);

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

	public static bool IsLikelyTextFile(string path) {
		string name = Path.GetFileName(path);
		string ext = Path.GetExtension(path);

		if (!string.IsNullOrEmpty(ext) && ExcludedBinaryExtensions.Contains(ext)) {
			return false;
		}

		if (KnownTextFileNames.Contains(name)) {
			return true;
		}

		if (!string.IsNullOrEmpty(ext) && TextExtensions.Contains(ext)) {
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

	public static EncodingResult Detect(string filePath) {
		try {
			using FileStream stream = File.OpenRead(filePath);
			if (stream.Length == 0) {
				return new EncodingResult(
					LocText.Res(static () => Strings.DetEmptyFile),
					null,
					1.0,
					false,
					LocText.Res(static () => Strings.DetEmptyLen0),
					LocText.Res(static () => Strings.LineEndingNone));
			}

			int length = (int)Math.Min(stream.Length, SampleSize);
			bool isTruncated = stream.Length > SampleSize;
			byte[] buffer = ArrayPool<byte>.Shared.Rent(length);
			try {
				int read = ReadUpTo(stream, buffer, length);
				if (read == 0) {
					return new EncodingResult(
						LocText.Res(static () => Strings.DetEmptyFile),
						null,
						1.0,
						false,
						LocText.Res(static () => Strings.DetEmptyUnreadable),
						LocText.Res(static () => Strings.LineEndingNone));
				}

				return DetectBuffer(buffer, read, isTruncated);
			} finally {
				ArrayPool<byte>.Shared.Return(buffer);
			}
		} catch (Exception ex) {
			Debug.WriteLine(ex);
			string message = ex.Message;
			return new EncodingResult(
				LocText.Res(static () => Strings.DetReadFailed),
				null,
				0,
				false,
				LocText.Literal(message));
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
				LocText.Res(static () => Strings.LineEndingNone));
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

	private static EncodingResult DetectBuffer(byte[] buffer, int length, bool isTruncated) {
		ReadOnlySpan<byte> sample = buffer.AsSpan(0, length);

		string? bom = DetectBom(sample);
		LocText lineEnding = DetectLineEnding(sample, bom);

		if (bom is not null) {
			return new EncodingResult(bom, bom, 1.0, true, LocText.Res(static () => Strings.DetByBom), lineEnding);
		}

		if (Ascii.IsValid(sample)) {
			return new EncodingResult("ASCII", "ASCII", 1.0, false, LocText.Res(static () => Strings.DetAscii), lineEnding);
		}

		EncodingResult? chineseFallback = TryChineseFallbacks(sample);
		DetectionResult detection = CharsetDetector.DetectFromBytes(buffer, 0, length);
		DetectionDetail? best = detection.Detected;

		if (best?.EncodingName is null) {
			return WithLineEnding(
				chineseFallback
				?? new EncodingResult(
					LocText.Res(static () => Strings.DetUnknown),
					null,
					0,
					false,
					LocText.Res(static () => Strings.DetUnknownDetail)),
				lineEnding);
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
					lineEnding);
			}

			return WithLineEnding(
				chineseFallback
				?? new EncodingResult(
					LocText.Res(static () => Strings.DetUnknown),
					null,
					0,
					false,
					LocText.Res(static () => Strings.DetInvalidUtf8)),
				lineEnding);
		}

		if (display is "GB18030" or "GBK" or "GB2312") {
			return WithLineEnding(
				RefineChineseFamily(sample, confidence)
				?? chineseFallback
				?? new EncodingResult(
					display,
					display,
					confidence,
					false,
					LocText.Res(() => Loc.Format(Strings.DetHeuristic, confidence))),
				lineEnding);
		}

		if (chineseFallback is not null) {
			bool preferChinese = !IsCommonTextEncoding(display) || confidence < chineseFallback.Confidence;
			if (preferChinese) {
				LocText baseDetail = chineseFallback.Detail;
				return chineseFallback with {
					Detail = LocText.Res(() => Loc.Format(Strings.DetOverride, baseDetail.Resolve(), display, confidence)),
					LineEnding = lineEnding
				};
			}
		}

		return new EncodingResult(
			display,
			best.EncodingName,
			confidence,
			false,
			LocText.Res(() => Loc.Format(Strings.DetHeuristic, confidence)),
			lineEnding);
	}

	private static EncodingResult WithLineEnding(EncodingResult result, LocText lineEnding) =>
		result with { LineEnding = lineEnding };

	/// <summary>
	/// Detects CRLF / LF / CR / Mixed / None from a sample buffer.
	/// UTF-16 and UTF-32 BOM files are scanned using their native code unit widths.
	/// </summary>
	public static LocText DetectLineEnding(ReadOnlySpan<byte> data, string? bomName = null) {
		bool hasCrlf = false;
		bool hasLf = false;
		bool hasCr = false;

		switch (bomName) {
			case "UTF-16 LE":
				ScanUtf16(data, isBigEndian: false, ref hasCrlf, ref hasLf, ref hasCr);
				break;
			case "UTF-16 BE":
				ScanUtf16(data, isBigEndian: true, ref hasCrlf, ref hasLf, ref hasCr);
				break;
			case "UTF-32 LE":
				ScanUtf32(data, isBigEndian: false, ref hasCrlf, ref hasLf, ref hasCr);
				break;
			case "UTF-32 BE":
				ScanUtf32(data, isBigEndian: true, ref hasCrlf, ref hasLf, ref hasCr);
				break;
			default:
				ScanSingleByte(data, ref hasCrlf, ref hasLf, ref hasCr);
				break;
		}

		int kinds = (hasCrlf ? 1 : 0) + (hasLf ? 1 : 0) + (hasCr ? 1 : 0);
		if (kinds == 0) {
			return LocText.Res(static () => Strings.LineEndingNone);
		}

		if (kinds > 1) {
			return LocText.Res(static () => Strings.LineEndingMixed);
		}

		if (hasCrlf) {
			return "CRLF";
		}

		return hasLf ? "LF" : "CR";
	}

	private static void ScanSingleByte(
		ReadOnlySpan<byte> data, ref bool hasCrlf, ref bool hasLf, ref bool hasCr) {
		for (int i = 0; i < data.Length; i++) {
			byte b = data[i];
			if (b == 0x0D) {
				if (i + 1 < data.Length && data[i + 1] == 0x0A) {
					hasCrlf = true;
					i++;
				} else {
					hasCr = true;
				}
			} else if (b == 0x0A) {
				hasLf = true;
			}
		}
	}

	private static void ScanUtf16(
		ReadOnlySpan<byte> data, bool isBigEndian, ref bool hasCrlf, ref bool hasLf, ref bool hasCr) {
		for (int i = 0; i + 1 < data.Length; i += 2) {
			ushort unit = isBigEndian
				? BinaryPrimitives.ReadUInt16BigEndian(data.Slice(i, 2))
				: BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(i, 2));

			if (unit == '\r') {
				if (i + 3 < data.Length) {
					ushort next = isBigEndian
						? BinaryPrimitives.ReadUInt16BigEndian(data.Slice(i + 2, 2))
						: BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(i + 2, 2));
					if (next == '\n') {
						hasCrlf = true;
						i += 2;
						continue;
					}
				}

				hasCr = true;
			} else if (unit == '\n') {
				hasLf = true;
			}
		}
	}

	private static void ScanUtf32(
		ReadOnlySpan<byte> data, bool isBigEndian, ref bool hasCrlf, ref bool hasLf, ref bool hasCr) {
		for (int i = 0; i + 3 < data.Length; i += 4) {
			uint unit = isBigEndian
				? BinaryPrimitives.ReadUInt32BigEndian(data.Slice(i, 4))
				: BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(i, 4));

			if (unit == '\r') {
				if (i + 7 < data.Length) {
					uint next = isBigEndian
						? BinaryPrimitives.ReadUInt32BigEndian(data.Slice(i + 4, 4))
						: BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(i + 4, 4));
					if (next == '\n') {
						hasCrlf = true;
						i += 4;
						continue;
					}
				}

				hasCr = true;
			} else if (unit == '\n') {
				hasLf = true;
			}
		}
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
				LocText.Res(static () => Strings.DetGb18030Four));
		}

		Encoding? gbk = GetEncodingOrNull("GBK") ?? GetEncodingOrNull(936);
		if (gbk is not null && LooksLikeValidEncoding(sample, gbk)) {
			if (LooksLikeValidGb2312(sample) && !ContainsGbkOnlyBytes(sample)) {
				return new EncodingResult(
					"GB2312",
					"GB2312",
					Math.Max(confidence, 0.85),
					false,
					LocText.Res(static () => Strings.DetGb2312));
			}

			return new EncodingResult(
				"GBK",
				"GBK",
				Math.Max(confidence, 0.9),
				false,
				LocText.Res(static () => Strings.DetGbk));
		}

		return new EncodingResult(
			"GB18030",
			"GB18030",
			confidence,
			false,
			LocText.Res(() => Loc.Format(Strings.DetHeuristic, confidence)));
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
					LocText.Res(static () => Strings.DetChineseFallback));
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
}
