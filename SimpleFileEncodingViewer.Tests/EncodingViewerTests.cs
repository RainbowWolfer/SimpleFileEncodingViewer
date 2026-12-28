using System.Collections.Specialized;
using System.IO;
using System.Text;
using ClosedXML.Excel;
using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;
using SimpleFileEncodingViewer.Services;
using Xunit;

namespace SimpleFileEncodingViewer.Tests;

public sealed class EncodingViewerTests {
	static EncodingViewerTests() {
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
		Loc.Initialize(Loc.English);
	}

	[Fact]
	public void DetectBytes_Empty_ReturnsEmptyFile() {
		EncodingResult result = EncodingDetector.DetectBytes([]);

		Assert.Equal(Strings.DetEmptyFile, result.DisplayName.Resolve());
		Assert.Equal(Strings.LineEndingNone, result.LineEnding.Resolve());
		Assert.False(result.HasBom);
	}

	[Fact]
	public void DetectBytes_Ascii_CrlfAndLfAndMixed() {
		EncodingResult crlf = EncodingDetector.DetectBytes("hello\r\nworld\r\n"u8);
		Assert.Equal("ASCII", crlf.DisplayName.Resolve());
		Assert.Equal("CRLF", crlf.LineEnding.Resolve());
		Assert.Equal(LineEndingCategory.Normal, crlf.LineEndingKind);

		EncodingResult lf = EncodingDetector.DetectBytes("hello\nworld\n"u8);
		Assert.Equal("ASCII", lf.DisplayName.Resolve());
		Assert.Equal("LF", lf.LineEnding.Resolve());

		EncodingResult cr = EncodingDetector.DetectBytes("hello\rworld\r"u8);
		Assert.Equal("ASCII", cr.DisplayName.Resolve());
		Assert.Equal("CR", cr.LineEnding.Resolve());

		EncodingResult mixed = EncodingDetector.DetectBytes("hello\r\nworld\n"u8);
		Assert.Equal("ASCII", mixed.DisplayName.Resolve());
		Assert.Equal(Strings.LineEndingMixed, mixed.LineEnding.Resolve());
		Assert.Equal(LineEndingCategory.Warning, mixed.LineEndingKind);
	}

	[Fact]
	public void DetectBytes_BomVariants_AndLineEndings() {
		byte[] utf8Bom = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes("你好\n世界\n")];
		EncodingResult r8 = EncodingDetector.DetectBytes(utf8Bom);
		Assert.Equal("UTF-8 BOM", r8.DisplayName.Resolve());
		Assert.True(r8.HasBom);
		Assert.Equal("LF", r8.LineEnding.Resolve());

		byte[] utf16Le = [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("line1\r\nline2\r\n")];
		EncodingResult r16Le = EncodingDetector.DetectBytes(utf16Le);
		Assert.Equal("UTF-16 LE", r16Le.DisplayName.Resolve());
		Assert.True(r16Le.HasBom);
		Assert.Equal("CRLF", r16Le.LineEnding.Resolve());

		byte[] utf16Be = [.. Encoding.BigEndianUnicode.GetPreamble(), .. Encoding.BigEndianUnicode.GetBytes("line1\nline2\n")];
		EncodingResult r16Be = EncodingDetector.DetectBytes(utf16Be);
		Assert.Equal("UTF-16 BE", r16Be.DisplayName.Resolve());
		Assert.True(r16Be.HasBom);
		Assert.Equal("LF", r16Be.LineEnding.Resolve());

		byte[] utf32Le = [.. Encoding.UTF32.GetPreamble(), .. Encoding.UTF32.GetBytes("a\r\nb\r\n")];
		EncodingResult r32Le = EncodingDetector.DetectBytes(utf32Le);
		Assert.Equal("UTF-32 LE", r32Le.DisplayName.Resolve());
		Assert.True(r32Le.HasBom);
		Assert.Equal("CRLF", r32Le.LineEnding.Resolve());

		Encoding utf32BeEnc = new UTF32Encoding(bigEndian: true, byteOrderMark: true);
		byte[] utf32Be = [.. utf32BeEnc.GetPreamble(), .. utf32BeEnc.GetBytes("a\nb\n")];
		EncodingResult r32Be = EncodingDetector.DetectBytes(utf32Be);
		Assert.Equal("UTF-32 BE", r32Be.DisplayName.Resolve());
		Assert.True(r32Be.HasBom);
		Assert.Equal("LF", r32Be.LineEnding.Resolve());
	}

	[Fact]
	public void DetectBytes_Utf16WithoutBom_DetectsCrlfInsteadOfMixed() {
		Encoding utf16LeNoBom = new UnicodeEncoding(bigEndian: false, byteOrderMark: false);
		byte[] leBytes = utf16LeNoBom.GetBytes("Alpha line one\r\nBeta line two\r\nGamma line three\r\n");
		EncodingResult leResult = EncodingDetector.DetectBytes(leBytes);
		Assert.Equal("UTF-16 LE", leResult.DisplayName.Resolve());
		Assert.False(leResult.HasBom);
		Assert.Equal("CRLF", leResult.LineEnding.Resolve());

		Encoding utf16BeNoBom = new UnicodeEncoding(bigEndian: true, byteOrderMark: false);
		byte[] beBytes = utf16BeNoBom.GetBytes("Alpha line one\r\nBeta line two\r\nGamma line three\r\n");
		EncodingResult beResult = EncodingDetector.DetectBytes(beBytes);
		Assert.Equal("UTF-16 BE", beResult.DisplayName.Resolve());
		Assert.False(beResult.HasBom);
		Assert.Equal("CRLF", beResult.LineEnding.Resolve());
	}

	[Fact]
	public void DetectBytes_BinaryNulContent_MarkedAsBinary() {
		byte[] binary = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];
		EncodingResult result = EncodingDetector.DetectBytes(binary);

		Assert.True(result.IsBinary);
		Assert.Equal(Strings.DetBinary, result.DisplayName.Resolve());
	}

	[Fact]
	public void Detect_LargeFile_DetectsUtf8AndLineEndingBeyond64KbAndAcrossChunkBoundary() {
		string tempDir = Path.Combine(Path.GetTempPath(), "sfev_large_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(tempDir);

		try {
			// 1) Pure ASCII in first 64 KB, Chinese UTF-8 + mixed LF after 64 KB.
			string mixedPath = Path.Combine(tempDir, "large_utf8_mixed.txt");
			StringBuilder sb = new();
			while (sb.Length < 70_000) {
				sb.Append("0123456789abcdef0123456789abcdef\r\n");
			}

			sb.Append("后半段出现简体中文注释内容，确认不被误判为纯ASCII。\n");
			File.WriteAllText(mixedPath, sb.ToString(), new UTF8Encoding(false));

			EncodingResult mixedRes = EncodingDetector.Detect(mixedPath);
			Assert.Equal("UTF-8", mixedRes.DisplayName.Resolve());
			Assert.Equal(Strings.LineEndingMixed, mixedRes.LineEnding.Resolve());

			// 2) CRLF split exactly across the 65536-byte chunk boundary (byte 65535 = '\r', byte 65536 = '\n').
			string boundaryPath = Path.Combine(tempDir, "boundary_crlf.txt");
			byte[] data = new byte[65_540];
			Array.Fill(data, (byte)'a');
			data[65_535] = (byte)'\r';
			data[65_536] = (byte)'\n';
			data[65_538] = (byte)'\r';
			data[65_539] = (byte)'\n';
			File.WriteAllBytes(boundaryPath, data);

			EncodingResult boundaryRes = EncodingDetector.Detect(boundaryPath);
			Assert.Equal("ASCII", boundaryRes.DisplayName.Resolve());
			Assert.Equal("CRLF", boundaryRes.LineEnding.Resolve());
		} finally {
			Directory.Delete(tempDir, recursive: true);
		}
	}

	[Fact]
	public void DetectBytes_Utf8WithoutBom_AndTruncatedSampleBoundary() {
		string text = string.Concat(Enumerable.Repeat("中文编码测试文本，包含多字节字符。\n", 20));
		byte[] bytes = Encoding.UTF8.GetBytes(text);

		EncodingResult full = EncodingDetector.DetectBytes(bytes);
		Assert.Equal("UTF-8", full.DisplayName.Resolve());
		Assert.False(full.HasBom);
		Assert.Equal("LF", full.LineEnding.Resolve());

		byte[] withoutNewline = Encoding.UTF8.GetBytes("中文编码测试文本，包含多字节字符。中文测试");
		ReadOnlySpan<byte> truncated = withoutNewline.AsSpan(0, withoutNewline.Length - 1);
		EncodingResult partial = EncodingDetector.DetectBytes(truncated, isTruncated: true);
		Assert.Equal("UTF-8", partial.DisplayName.Resolve());
	}

	[Fact]
	public void DetectBytes_ChineseEncodings_Gb2312_Gbk_Gb18030() {
		Encoding gbk = Encoding.GetEncoding(936);
		byte[] gb2312Bytes = gbk.GetBytes("这是一段用于编码检测的简体中文普通文本，全部位于标准常用汉字范围。\r\n第二行继续补充中文内容。\r\n");
		EncodingResult rGb2312 = EncodingDetector.DetectBytes(gb2312Bytes);
		Assert.Contains(rGb2312.DisplayName.Resolve(), new[] { "GB2312", "GBK" });
		Assert.Equal("CRLF", rGb2312.LineEnding.Resolve());
		Assert.Equal(EncodingCategory.Legacy, rGb2312.EncodingKind);

		byte[] gbkOnlyBytes = gbk.GetBytes("朱镕基编码测试，包含扩展汉字镕與堃以确认识别为GBK。\r\n");
		EncodingResult rGbk = EncodingDetector.DetectBytes(gbkOnlyBytes);
		Assert.Equal("GBK", rGbk.DisplayName.Resolve());

		Encoding gb18030 = Encoding.GetEncoding(54936);
		byte[] gb18030Bytes = gb18030.GetBytes("包含四字节生僻字𠮷与𠀀的中文内容测试。\n");
		EncodingResult rGb18030 = EncodingDetector.DetectBytes(gb18030Bytes);
		Assert.Equal("GB18030", rGb18030.DisplayName.Resolve());
	}

	[Fact]
	public void IsLikelyTextFile_FiltersBinaryAndRecognizesText() {
		Assert.True(EncodingDetector.IsLikelyTextFile("Program.cs"));
		Assert.True(EncodingDetector.IsLikelyTextFile("SimpleFileEncodingViewer.slnx"));
		Assert.True(EncodingDetector.IsLikelyTextFile("Dockerfile"));
		Assert.True(EncodingDetector.IsLikelyTextFile("LICENSE"));
		Assert.False(EncodingDetector.IsLikelyTextFile("app.exe"));
		Assert.False(EncodingDetector.IsLikelyTextFile("library.dll"));
		Assert.False(EncodingDetector.IsLikelyTextFile("image.png"));
		Assert.False(EncodingDetector.IsLikelyTextFile("symbols.pdb"));
	}

	[Fact]
	public void DirectoryScanner_ShouldSkipDirectory_IsCaseInsensitive() {
		Assert.True(DirectoryScanner.ShouldSkipDirectory("bin"));
		Assert.True(DirectoryScanner.ShouldSkipDirectory("BIN"));
		Assert.True(DirectoryScanner.ShouldSkipDirectory("Obj"));
		Assert.True(DirectoryScanner.ShouldSkipDirectory(".git"));
		Assert.True(DirectoryScanner.ShouldSkipDirectory("node_modules"));
		Assert.False(DirectoryScanner.ShouldSkipDirectory("Services"));
	}

	[Fact]
	public async Task DirectoryScanner_ParallelScan_BinaryFilter_IncludeIgnored_AndExport() {
		string tempDir = Path.Combine(Path.GetTempPath(), "sfev_test_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(tempDir);
		Directory.CreateDirectory(Path.Combine(tempDir, "src"));
		Directory.CreateDirectory(Path.Combine(tempDir, "BIN"));
		Directory.CreateDirectory(Path.Combine(tempDir, "empty_dir"));

		try {
			await File.WriteAllTextAsync(Path.Combine(tempDir, "README.md"), "# Title\nHello\n", new UTF8Encoding(false));
			await File.WriteAllTextAsync(Path.Combine(tempDir, "src", "Program.cs"), "// 中文注释\r\nclass A {}\r\n", new UTF8Encoding(true));
			await File.WriteAllTextAsync(Path.Combine(tempDir, "BIN", "ignored.cs"), "ignored", new UTF8Encoding(false));
			await File.WriteAllBytesAsync(Path.Combine(tempDir, "src", "icon.png"), [0x89, 0x50, 0x4E, 0x47]);
			// Unknown extension small binary file should be filtered out by NUL check.
			await File.WriteAllBytesAsync(Path.Combine(tempDir, "src", "blob_noext"), [0x01, 0x02, 0x00, 0x00, 0xFF, 0xFE]);

			FileTreeNode? root = await DirectoryScanner.ScanAsync(tempDir);
			Assert.NotNull(root);
			Assert.Equal(2, root.CountFiles());
			Assert.Equal(2, root.FileCount);
			Assert.DoesNotContain(root.Children, c => c.Name.Equals("BIN", StringComparison.OrdinalIgnoreCase));
			Assert.DoesNotContain(root.Children, c => c.Name.Equals("empty_dir", StringComparison.OrdinalIgnoreCase));

			FileTreeNode? rootWithIgnored = await DirectoryScanner.ScanAsync(tempDir, includeIgnoredDirectories: true);
			Assert.NotNull(rootWithIgnored);
			Assert.Equal(3, rootWithIgnored.CountFiles());
			Assert.Contains(rootWithIgnored.Children, c => c.Name.Equals("BIN", StringComparison.OrdinalIgnoreCase));

			FileTreeNode summary = EncodingSummaryBuilder.Build(root);
			Assert.Equal(2, summary.Children.Count);
			Assert.All(summary.Children[0].Children, g => {
				Assert.Equal(SummaryFilterKind.Encoding, g.FilterKind);
				Assert.False(string.IsNullOrWhiteSpace(g.FilterValue));
			});
			Assert.All(summary.Children[1].Children, g => {
				Assert.Equal(SummaryFilterKind.LineEnding, g.FilterKind);
				Assert.False(string.IsNullOrWhiteSpace(g.FilterValue));
			});

			string xlsxPath = Path.Combine(tempDir, "report.xlsx");
			await ExcelExportService.ExportAsync(xlsxPath, root);
			Assert.True(File.Exists(xlsxPath));

			using XLWorkbook wb = new(xlsxPath);
			Assert.Equal(2, wb.Worksheets.Count);
			Assert.True(wb.Worksheet(1).RowsUsed().Count() >= 4);
		} finally {
			Directory.Delete(tempDir, recursive: true);
		}
	}

	[Fact]
	public void TreeFlatView_BulkReset_AndFiltering() {
		FileTreeNode root = new() { Name = "root", FullPath = "C:\\root", IsDirectory = true };
		FileTreeNode subA = new() { Name = "src", FullPath = "C:\\root\\src", IsDirectory = true };
		FileTreeNode subB = new() { Name = "docs", FullPath = "C:\\root\\docs", IsDirectory = true };
		subA.Children.Add(new FileTreeNode { Name = "a.cs", FullPath = "C:\\root\\src\\a.cs", EncodingDisplay = "UTF-8", LineEndingDisplay = "CRLF" });
		subA.Children.Add(new FileTreeNode { Name = "b.cs", FullPath = "C:\\root\\src\\b.cs", EncodingDisplay = "GBK", LineEndingDisplay = "Mixed" });
		subB.Children.Add(new FileTreeNode { Name = "readme.md", FullPath = "C:\\root\\docs\\readme.md", EncodingDisplay = "ASCII", LineEndingDisplay = "LF" });
		root.Children.Add(subA);
		root.Children.Add(subB);

		TreeFlatView view = new();
		int resetEvents = 0;
		view.Rows.CollectionChanged += (_, args) => {
			if (args.Action == NotifyCollectionChangedAction.Reset) {
				resetEvents++;
			}
		};

		view.SetRoot(root);
		Assert.Equal(6, view.Rows.Count);
		Assert.Equal(1, resetEvents);

		view.SetFilter(null, "GBK", null);
		Assert.True(view.HasActiveFilter);
		Assert.Equal(1, view.MatchedFileCount);
		// Includes root -> src -> b.cs (docs excluded).
		Assert.Equal(["root", "src", "b.cs"], view.Rows.Select(r => r.Name).ToArray());

		view.SetFilter("readme", null, "LF");
		Assert.Equal(1, view.MatchedFileCount);
		Assert.Equal(["root", "docs", "readme.md"], view.Rows.Select(r => r.Name).ToArray());

		view.ClearFilter();
		Assert.False(view.HasActiveFilter);
		Assert.Equal(6, view.Rows.Count);
	}

	[Fact]
	public void AppSettingsService_SaveAndLoad_SanitizesInvalidValues() {
		string tempDir = Path.Combine(Path.GetTempPath(), "sfev_cfg_" + Guid.NewGuid().ToString("N"));
		string cfgPath = Path.Combine(tempDir, "settings.json");

		try {
			AppSettings saved = new() {
				Language = "zh-Hans",
				ThemeMode = AppThemeMode.Dark,
				WindowWidth = 1280,
				WindowHeight = 760,
				IsMaximized = true,
				LastDirectory = "C:\\Demo",
				IncludeIgnoredDirectories = true
			};

			AppSettingsService.SaveTo(cfgPath, saved);
			AppSettings loaded = AppSettingsService.LoadFrom(cfgPath);

			Assert.Equal("zh-Hans", loaded.Language);
			Assert.Equal(AppThemeMode.Dark, loaded.ThemeMode);
			Assert.Equal(1280, loaded.WindowWidth);
			Assert.Equal(760, loaded.WindowHeight);
			Assert.True(loaded.IsMaximized);
			Assert.Equal("C:\\Demo", loaded.LastDirectory);
			Assert.True(loaded.IncludeIgnoredDirectories);

			// Out-of-range dimensions sanitize back to defaults.
			AppSettingsService.SaveTo(cfgPath, new AppSettings { WindowWidth = 50, WindowHeight = 50 });
			AppSettings sanitized = AppSettingsService.LoadFrom(cfgPath);
			Assert.Equal(1120, sanitized.WindowWidth);
			Assert.Equal(640, sanitized.WindowHeight);
		} finally {
			Directory.Delete(tempDir, recursive: true);
		}
	}

	[Fact]
	public void ExcelExportService_SanitizeSheetName_HandlesInvalidAndLongNames() {
		Assert.Equal("A_B_C", ExcelExportService.SanitizeSheetName("A:B/C"));
		Assert.Equal("Sheet", ExcelExportService.SanitizeSheetName("   "));
		Assert.Equal(31, ExcelExportService.SanitizeSheetName(new string('X', 40)).Length);
	}

	[Fact]
	public void App_ResolveStartupDirectory_HandlesDirFileAndInvalid() {
		string tempDir = Path.Combine(Path.GetTempPath(), "sfev_arg_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(tempDir);
		string file = Path.Combine(tempDir, "sample.txt");
		File.WriteAllText(file, "ok");

		try {
			Assert.Equal(tempDir, App.ResolveStartupDirectory([tempDir]));
			Assert.Equal(tempDir, App.ResolveStartupDirectory([file]));
			Assert.Null(App.ResolveStartupDirectory([Path.Combine(tempDir, "missing_path")]));
			Assert.Null(App.ResolveStartupDirectory([]));
		} finally {
			Directory.Delete(tempDir, recursive: true);
		}
	}
}
