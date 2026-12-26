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

		EncodingResult lf = EncodingDetector.DetectBytes("hello\nworld\n"u8);
		Assert.Equal("ASCII", lf.DisplayName.Resolve());
		Assert.Equal("LF", lf.LineEnding.Resolve());

		EncodingResult cr = EncodingDetector.DetectBytes("hello\rworld\r"u8);
		Assert.Equal("ASCII", cr.DisplayName.Resolve());
		Assert.Equal("CR", cr.LineEnding.Resolve());

		EncodingResult mixed = EncodingDetector.DetectBytes("hello\r\nworld\n"u8);
		Assert.Equal("ASCII", mixed.DisplayName.Resolve());
		Assert.Equal(Strings.LineEndingMixed, mixed.LineEnding.Resolve());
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
	public void DetectBytes_Utf8WithoutBom_AndTruncatedSampleBoundary() {
		string text = string.Concat(Enumerable.Repeat("中文编码测试文本，包含多字节字符。\n", 20));
		byte[] bytes = Encoding.UTF8.GetBytes(text);

		EncodingResult full = EncodingDetector.DetectBytes(bytes);
		Assert.Equal("UTF-8", full.DisplayName.Resolve());
		Assert.False(full.HasBom);
		Assert.Equal("LF", full.LineEnding.Resolve());

		// Slice off 1 byte from the trailing 3-byte Chinese character to simulate a 64 KB sample boundary.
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

		// Character '镕' (U+9555) is GBK-only (trail byte outside A1-FE).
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
	public async Task DirectoryScanner_Summary_And_ExcelExport_EndToEnd() {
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

			FileTreeNode? root = await DirectoryScanner.ScanAsync(tempDir);
			Assert.NotNull(root);
			Assert.Equal(2, root.CountFiles());
			Assert.DoesNotContain(root.Children, c => c.Name.Equals("BIN", StringComparison.OrdinalIgnoreCase));
			Assert.DoesNotContain(root.Children, c => c.Name.Equals("empty_dir", StringComparison.OrdinalIgnoreCase));

			FileTreeNode summary = EncodingSummaryBuilder.Build(root);
			Assert.Equal(2, summary.Children.Count);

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
	public void TreeFlatView_BulkReset_FiresSingleResetNotification() {
		FileTreeNode root = new() { Name = "root", IsDirectory = true };
		FileTreeNode sub = new() { Name = "sub", IsDirectory = true };
		sub.Children.Add(new FileTreeNode { Name = "a.cs", IsDirectory = false });
		sub.Children.Add(new FileTreeNode { Name = "b.cs", IsDirectory = false });
		root.Children.Add(sub);

		TreeFlatView view = new();
		int resetEvents = 0;
		view.Rows.CollectionChanged += (_, args) => {
			if (args.Action == NotifyCollectionChangedAction.Reset) {
				resetEvents++;
			}
		};

		view.SetRoot(root);
		Assert.Equal(4, view.Rows.Count);
		Assert.Equal(1, resetEvents);

		view.CollapseAll();
		Assert.Equal(2, view.Rows.Count);
		Assert.Equal(2, resetEvents);

		view.Toggle(sub);
		Assert.Equal(4, view.Rows.Count);
		Assert.Equal(3, resetEvents);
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
