using ClosedXML.Excel;
using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;

namespace SimpleFileEncodingViewer.Services;

public static class ExcelExportService
{
    public static void Export(string filePath, FileTreeNode scanRoot)
    {
        using var workbook = new XLWorkbook();

        WriteFilesSheet(workbook.Worksheets.Add(SanitizeSheetName(Loc.T("SheetFiles"))), scanRoot);
        WriteSummarySheet(workbook.Worksheets.Add(SanitizeSheetName(Loc.T("SheetSummary"))), scanRoot);

        workbook.SaveAs(filePath);
    }

    private static void WriteFilesSheet(IXLWorksheet sheet, FileTreeNode root)
    {
        sheet.Cell(1, 1).Value = Loc.T("ColLevel");
        sheet.Cell(1, 2).Value = Loc.T("ColType");
        sheet.Cell(1, 3).Value = Loc.T("ColName");
        sheet.Cell(1, 4).Value = Loc.T("ColEncoding");
        sheet.Cell(1, 5).Value = Loc.T("ColLineEnding");
        sheet.Cell(1, 6).Value = Loc.T("ColConfidence");
        sheet.Cell(1, 7).Value = Loc.T("ColPath");
        sheet.Cell(1, 8).Value = Loc.T("ColDetail");
        StyleHeader(sheet.Range(1, 1, 1, 8));

        var row = 2;
        WriteFileRows(sheet, root, depth: 0, ref row);

        sheet.Columns().AdjustToContents(1, 80);
        sheet.SheetView.FreezeRows(1);
    }

    private static void WriteFileRows(IXLWorksheet sheet, FileTreeNode node, int depth, ref int row)
    {
        sheet.Cell(row, 1).Value = depth;
        sheet.Cell(row, 2).Value = node.IsDirectory ? Loc.T("TypeFolder") : Loc.T("TypeFile");
        sheet.Cell(row, 3).Value = new string(' ', depth * 2) + node.Name;
        sheet.Cell(row, 4).Value = node.EncodingDisplay;
        sheet.Cell(row, 5).Value = node.LineEndingDisplay;
        sheet.Cell(row, 6).Value = node.ConfidenceDisplay;
        sheet.Cell(row, 7).Value = node.FullPath;
        sheet.Cell(row, 8).Value = node.Detail;
        row++;

        foreach (var child in node.Children)
        {
            WriteFileRows(sheet, child, depth + 1, ref row);
        }
    }

    private static void WriteSummarySheet(IXLWorksheet sheet, FileTreeNode scanRoot)
    {
        sheet.Cell(1, 1).Value = Loc.T("ColType");
        sheet.Cell(1, 2).Value = Loc.T("ColEncodingOrFile");
        sheet.Cell(1, 3).Value = Loc.T("ColCount");
        sheet.Cell(1, 4).Value = Loc.T("ColName");
        sheet.Cell(1, 5).Value = Loc.T("ColPath");
        sheet.Cell(1, 6).Value = Loc.T("ColLineEnding");
        sheet.Cell(1, 7).Value = Loc.T("ColConfidence");
        sheet.Cell(1, 8).Value = Loc.T("ColDetail");
        StyleHeader(sheet.Range(1, 1, 1, 8));

        var summary = EncodingSummaryBuilder.Build(scanRoot);
        var row = 2;

        foreach (var section in summary.Children)
        {
            sheet.Cell(row, 1).Value = section.Name;
            sheet.Cell(row, 2).Value = section.Name;
            sheet.Cell(row, 3).Value = section.Children.Sum(g => g.Children.Count);
            sheet.Cell(row, 4).Value = section.Name;
            sheet.Cell(row, 8).Value = section.Detail;
            sheet.Row(row).Style.Font.SetBold();
            row++;

            foreach (var group in section.Children)
            {
                sheet.Cell(row, 1).Value = section.Name;
                sheet.Cell(row, 2).Value = group.Name;
                sheet.Cell(row, 3).Value = group.Children.Count;
                sheet.Cell(row, 4).Value = group.Name;
                sheet.Cell(row, 8).Value = group.Detail;
                sheet.Row(row).Style.Font.SetBold();
                row++;

                foreach (var file in group.Children)
                {
                    sheet.Cell(row, 1).Value = section.Name;
                    sheet.Cell(row, 2).Value = group.Name;
                    sheet.Cell(row, 3).Value = "";
                    sheet.Cell(row, 4).Value = file.Name;
                    sheet.Cell(row, 5).Value = file.FullPath;
                    sheet.Cell(row, 6).Value = file.LineEndingDisplay;
                    sheet.Cell(row, 7).Value = file.ConfidenceDisplay;
                    sheet.Cell(row, 8).Value = file.Detail;
                    row++;
                }
            }
        }

        sheet.Columns().AdjustToContents(1, 80);
        sheet.SheetView.FreezeRows(1);
    }

    private static void StyleHeader(IXLRange range)
    {
        range.Style.Font.SetBold();
        range.Style.Fill.SetBackgroundColor(XLColor.FromHtml("#F6F8FA"));
    }

    private static string SanitizeSheetName(string name)
    {
        var invalid = new[] { ':', '\\', '/', '?', '*', '[', ']' };
        foreach (var ch in invalid)
        {
            name = name.Replace(ch, '_');
        }

        if (name.Length > 31)
        {
            name = name[..31];
        }

        return string.IsNullOrWhiteSpace(name) ? "Sheet" : name;
    }
}
