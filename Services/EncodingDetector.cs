using System.IO;
using System.Text;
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

public static class EncodingDetector
{
    private const int SampleSize = 64 * 1024;

    private const long SmallFileThresholdBytes = 10 * 1024;

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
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
        ".csproj", ".vbproj", ".fsproj", ".sln", ".props", ".targets",
        ".resx", ".DotSettings", ".http", ".graphql", ".proto",
        ".vue", ".svelte", ".razor", ".cshtml", ".aspx", ".ascx",
        ".dockerfile", ".env", ".properties", ".gradle", ".cmake",
        ".r", ".lua", ".pl", ".pm", ".dart", ".ex", ".exs", ".erl",
        ".clj", ".cljs", ".edn", ".hs", ".elm", ".zig", ".nim"
    };

    /// <summary>
    /// Binary / non-text suffixes that should never be treated as text,
    /// even when the file is smaller than 10 KB.
    /// </summary>
    private static readonly HashSet<string> ExcludedBinaryExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".pbd", ".pdb", ".sys", ".drv", ".ocx", ".cpl",
        ".so", ".dylib", ".a", ".lib", ".o", ".obj", ".bin",
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico", ".webp", ".tif", ".tiff", ".svgz",
        ".mp3", ".mp4", ".avi", ".mkv", ".wav", ".flac", ".mov", ".wmv",
        ".zip", ".7z", ".rar", ".gz", ".tar", ".bz2", ".xz", ".cab", ".iso",
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".ttf", ".otf", ".woff", ".woff2", ".eot",
        ".class", ".jar", ".war", ".ear", ".nupkg", ".vsix",
        ".db", ".sqlite", ".mdb", ".accdb",
        ".pyd", ".node", ".wasm", ".dat", ".pak", ".cache"
    };

    private static readonly (byte[] Bom, string Name)[] BomSignatures =
    [
        ([0xEF, 0xBB, 0xBF], "UTF-8 BOM"),
        ([0xFF, 0xFE, 0x00, 0x00], "UTF-32 LE"),
        ([0x00, 0x00, 0xFE, 0xFF], "UTF-32 BE"),
        ([0xFF, 0xFE], "UTF-16 LE"),
        ([0xFE, 0xFF], "UTF-16 BE"),
    ];

    public static bool IsLikelyTextFile(string path)
    {
        var name = Path.GetFileName(path);
        var ext = Path.GetExtension(path);

        if (!string.IsNullOrEmpty(ext) && ExcludedBinaryExtensions.Contains(ext))
        {
            return false;
        }

        if (string.Equals(name, "Dockerfile", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "Makefile", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "CMakeLists.txt", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "LICENSE", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "README", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(ext) && TextExtensions.Contains(ext))
        {
            return true;
        }

        // Extensionless or unknown type: include when small enough.
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length <= SmallFileThresholdBytes;
        }
        catch
        {
            return false;
        }
    }

    public static EncodingResult Detect(string filePath)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            if (stream.Length == 0)
            {
                return new EncodingResult(
                    LocText.Res(static () => Strings.DetEmptyFile),
                    null,
                    1.0,
                    false,
                    LocText.Res(static () => Strings.DetEmptyLen0),
                    LocText.Res(static () => Strings.LineEndingNone));
            }

            var length = (int)Math.Min(stream.Length, SampleSize);
            var buffer = new byte[length];
            var read = stream.Read(buffer, 0, length);
            if (read == 0)
            {
                return new EncodingResult(
                    LocText.Res(static () => Strings.DetEmptyFile),
                    null,
                    1.0,
                    false,
                    LocText.Res(static () => Strings.DetEmptyUnreadable),
                    LocText.Res(static () => Strings.LineEndingNone));
            }

            if (read < length)
            {
                Array.Resize(ref buffer, read);
            }

            var bom = DetectBom(buffer);
            var lineEnding = DetectLineEnding(buffer, bom);

            if (bom is not null)
            {
                return new EncodingResult(bom, bom, 1.0, true, LocText.Res(static () => Strings.DetByBom), lineEnding);
            }

            if (IsAscii(buffer))
            {
                return new EncodingResult("ASCII", "ASCII", 1.0, false, LocText.Res(static () => Strings.DetAscii), lineEnding);
            }

            var chineseFallback = TryChineseFallbacks(buffer);
            var detection = CharsetDetector.DetectFromBytes(buffer);
            var best = detection.Detected;

            if (best?.EncodingName is null)
            {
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

            var display = NormalizeEncodingName(best.EncodingName, best.Encoding);
            var confidence = best.Confidence;

            // UTF-8 only when it strictly validates.
            if (display == "UTF-8")
            {
                if (IsValidUtf8(buffer))
                {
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

            // Narrow / normalize Chinese family labels from the detector.
            if (display is "GB18030" or "GBK" or "GB2312")
            {
                return WithLineEnding(
                    RefineChineseFamily(buffer, confidence) ?? chineseFallback
                    ?? new EncodingResult(
                        display,
                        display,
                        confidence,
                        false,
                        LocText.Res(() => Loc.Format(Strings.DetHeuristic, confidence))),
                    lineEnding);
            }

            // Unlikely / weak detections: prefer Chinese match when available.
            if (chineseFallback is not null)
            {
                var preferChinese = !IsCommonTextEncoding(display)
                    || confidence < chineseFallback.Confidence;

                if (preferChinese)
                {
                    var baseDetail = chineseFallback.Detail;
                    return chineseFallback with
                    {
                        Detail = LocText.Res(() =>
                            Loc.Format(Strings.DetOverride, baseDetail.Resolve(), display, confidence)),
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
        catch (Exception ex)
        {
            var message = ex.Message;
            return new EncodingResult(
                LocText.Res(static () => Strings.DetReadFailed),
                null,
                0,
                false,
                LocText.Literal(message));
        }
    }

    private static EncodingResult WithLineEnding(EncodingResult result, LocText lineEnding) =>
        result with { LineEnding = lineEnding };

    /// <summary>
    /// Detects CRLF / LF / CR / Mixed / None from a sample buffer.
    /// UTF-16 BOM files are scanned as 16-bit code units.
    /// </summary>
    public static LocText DetectLineEnding(ReadOnlySpan<byte> data, string? bomName = null)
    {
        var hasCrlf = false;
        var hasLf = false;
        var hasCr = false;

        if (bomName is "UTF-16 LE" or "UTF-32 LE")
        {
            ScanUtf16Le(data, ref hasCrlf, ref hasLf, ref hasCr);
        }
        else if (bomName is "UTF-16 BE" or "UTF-32 BE")
        {
            ScanUtf16Be(data, ref hasCrlf, ref hasLf, ref hasCr);
        }
        else
        {
            ScanSingleByte(data, ref hasCrlf, ref hasLf, ref hasCr);
        }

        var kinds = (hasCrlf ? 1 : 0) + (hasLf ? 1 : 0) + (hasCr ? 1 : 0);
        if (kinds == 0)
        {
            return LocText.Res(static () => Strings.LineEndingNone);
        }

        if (kinds > 1)
        {
            return LocText.Res(static () => Strings.LineEndingMixed);
        }

        if (hasCrlf)
        {
            return "CRLF";
        }

        if (hasLf)
        {
            return "LF";
        }

        return "CR";
    }

    private static void ScanSingleByte(
        ReadOnlySpan<byte> data, ref bool hasCrlf, ref bool hasLf, ref bool hasCr)
    {
        for (var i = 0; i < data.Length; i++)
        {
            var b = data[i];
            if (b == 0x0D)
            {
                if (i + 1 < data.Length && data[i + 1] == 0x0A)
                {
                    hasCrlf = true;
                    i++;
                }
                else
                {
                    hasCr = true;
                }
            }
            else if (b == 0x0A)
            {
                hasLf = true;
            }
        }
    }

    private static void ScanUtf16Le(
        ReadOnlySpan<byte> data, ref bool hasCrlf, ref bool hasLf, ref bool hasCr)
    {
        for (var i = 0; i + 1 < data.Length; i += 2)
        {
            var unit = (char)(data[i] | (data[i + 1] << 8));
            if (unit == '\r')
            {
                if (i + 3 < data.Length)
                {
                    var next = (char)(data[i + 2] | (data[i + 3] << 8));
                    if (next == '\n')
                    {
                        hasCrlf = true;
                        i += 2;
                        continue;
                    }
                }

                hasCr = true;
            }
            else if (unit == '\n')
            {
                hasLf = true;
            }
        }
    }

    private static void ScanUtf16Be(
        ReadOnlySpan<byte> data, ref bool hasCrlf, ref bool hasLf, ref bool hasCr)
    {
        for (var i = 0; i + 1 < data.Length; i += 2)
        {
            var unit = (char)((data[i] << 8) | data[i + 1]);
            if (unit == '\r')
            {
                if (i + 3 < data.Length)
                {
                    var next = (char)((data[i + 2] << 8) | data[i + 3]);
                    if (next == '\n')
                    {
                        hasCrlf = true;
                        i += 2;
                        continue;
                    }
                }

                hasCr = true;
            }
            else if (unit == '\n')
            {
                hasLf = true;
            }
        }
    }

    private static string? DetectBom(ReadOnlySpan<byte> data)
    {
        foreach (var (bom, name) in BomSignatures)
        {
            if (data.Length >= bom.Length && data[..bom.Length].SequenceEqual(bom))
            {
                return name;
            }
        }

        return null;
    }

    private static bool IsAscii(ReadOnlySpan<byte> data)
    {
        foreach (var b in data)
        {
            if (b > 0x7F)
            {
                return false;
            }
        }

        return true;
    }

    private static string NormalizeEncodingName(string name, Encoding? encoding)
    {
        var key = name.Trim().ToLowerInvariant().Replace("_", "-").Replace(" ", "");

        return key switch
        {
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
            "shift_jis" or "shift-jis" or "sjis" or "windows-31j" => "Shift_JIS",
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

    private static EncodingResult? RefineChineseFamily(byte[] buffer, double confidence)
    {
        if (ContainsGb18030OnlySequences(buffer))
        {
            return new EncodingResult(
                "GB18030",
                "GB18030",
                Math.Max(confidence, 0.9),
                false,
                LocText.Res(static () => Strings.DetGb18030Four));
        }

        var gbk = GetEncodingOrNull("GBK") ?? GetEncodingOrNull(936);
        if (gbk is not null && LooksLikeValidEncoding(buffer, gbk))
        {
            // GB2312 ⊂ GBK ⊂ GB18030. On Windows, unmarked Simplified Chinese
            // files are almost always GBK; only label GB2312 when clearly subset
            // and the sample has little/no GBK-only byte patterns.
            if (LooksLikeValidGb2312(buffer) && !ContainsGbkOnlyBytes(buffer))
            {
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

    private static EncodingResult? TryChineseFallbacks(byte[] buffer)
    {
        var candidates = new (string Display, string Name, int CodePage)[]
        {
            ("GBK", "GBK", 936),
            ("GB2312", "GB2312", 936),
            ("GB18030", "GB18030", 54936),
            ("Big5", "Big5", 950),
        };

        EncodingResult? best = null;
        var bestScore = double.MinValue;

        foreach (var (display, name, codePage) in candidates)
        {
            var encoding = GetEncodingOrNull(name) ?? GetEncodingOrNull(codePage);
            if (encoding is null || !LooksLikeValidEncoding(buffer, encoding))
            {
                continue;
            }

            if (display == "GB2312" && (!LooksLikeValidGb2312(buffer) || ContainsGbkOnlyBytes(buffer)))
            {
                continue;
            }

            if (display == "GB18030" && !ContainsGb18030OnlySequences(buffer))
            {
                // Prefer GBK label when no 4-byte sequences are present.
                continue;
            }

            var score = ScoreDecodedText(encoding.GetString(buffer));
            // Slight preference for GBK on Windows Chinese text.
            if (display == "GBK")
            {
                score += 8;
            }

            if (score > bestScore)
            {
                bestScore = score;
                best = new EncodingResult(
                    display,
                    display,
                    Math.Clamp(0.6 + score / 180.0, 0.6, 0.95),
                    false,
                    LocText.Res(static () => Strings.DetChineseFallback));
            }
        }

        return best;
    }

    private static Encoding? GetEncodingOrNull(int codePage)
    {
        try
        {
            return Encoding.GetEncoding(codePage);
        }
        catch
        {
            return null;
        }
    }

    private static Encoding? GetEncodingOrNull(string name)
    {
        try
        {
            return Encoding.GetEncoding(name);
        }
        catch
        {
            return null;
        }
    }

    private static bool ContainsGbkOnlyBytes(byte[] buffer)
    {
        // GBK allows trail 0x40-0x7E / 0x80-0xFE; GB2312 trails are A1-FE.
        for (var i = 0; i < buffer.Length; i++)
        {
            var b = buffer[i];
            if (b <= 0x7F)
            {
                continue;
            }

            if (i + 1 >= buffer.Length)
            {
                return false;
            }

            var trail = buffer[i + 1];
            if (b is >= 0x81 and <= 0xFE && trail is (>= 0x40 and <= 0x7E) or (>= 0x80 and <= 0xA0))
            {
                return true;
            }

            i++;
        }

        return false;
    }

    private static bool IsValidUtf8(ReadOnlySpan<byte> data)
    {
        try
        {
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            _ = utf8.GetString(data);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool LooksLikeValidEncoding(byte[] buffer, Encoding? encoding)
    {
        if (encoding is null)
        {
            return false;
        }

        try
        {
            var decoder = encoding.GetDecoder();
            decoder.Fallback = DecoderFallback.ExceptionFallback;
            var charCount = decoder.GetCharCount(buffer, 0, buffer.Length, flush: true);
            var chars = new char[charCount];
            decoder.GetChars(buffer, 0, buffer.Length, chars, 0, flush: true);

            // Too many replacement-like control chars usually means wrong encoding.
            var weird = 0;
            foreach (var c in chars)
            {
                if (c == '\uFFFD' || char.IsControl(c) && c is not ('\r' or '\n' or '\t'))
                {
                    weird++;
                }
            }

            return weird < Math.Max(3, chars.Length / 50);
        }
        catch
        {
            return false;
        }
    }

    private static bool LooksLikeValidGb2312(byte[] buffer)
    {
        // GB2312 double-byte: lead A1-FE, trail A1-FE (rough practical check).
        for (var i = 0; i < buffer.Length; i++)
        {
            var b = buffer[i];
            if (b <= 0x7F)
            {
                continue;
            }

            if (i + 1 >= buffer.Length)
            {
                return false;
            }

            var lead = b;
            var trail = buffer[i + 1];
            if (lead is < 0xA1 or > 0xFE || trail is < 0xA1 or > 0xFE)
            {
                return false;
            }

            i++;
        }

        return true;
    }

    private static bool ContainsGb18030OnlySequences(byte[] buffer)
    {
        // GB18030 4-byte form: 81-FE, 30-39, 81-FE, 30-39
        for (var i = 0; i < buffer.Length - 3; i++)
        {
            var b0 = buffer[i];
            var b1 = buffer[i + 1];
            var b2 = buffer[i + 2];
            var b3 = buffer[i + 3];
            if (b0 is >= 0x81 and <= 0xFE &&
                b1 is >= 0x30 and <= 0x39 &&
                b2 is >= 0x81 and <= 0xFE &&
                b3 is >= 0x30 and <= 0x39)
            {
                return true;
            }
        }

        return false;
    }

    private static double ScoreDecodedText(string text)
    {
        var score = 0.0;
        foreach (var c in text)
        {
            if (c is >= '\u4E00' and <= '\u9FFF')
            {
                score += 2;
            }
            else if (char.IsLetterOrDigit(c) || char.IsWhiteSpace(c) || ".,;:!?()[]{}<>/\\-_+=*@#$%^&|\"'`~".Contains(c))
            {
                score += 0.2;
            }
            else if (c == '\uFFFD' || (char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
            {
                score -= 5;
            }
        }

        return score;
    }
}
