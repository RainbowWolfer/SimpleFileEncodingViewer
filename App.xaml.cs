using System.Text;
using System.Windows;
using SimpleFileEncodingViewer.Localization;

namespace SimpleFileEncodingViewer;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Required for GBK / GB2312 / GB18030 / Big5 on .NET (non-Framework).
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Loc.Initialize(Loc.English);
        base.OnStartup(e);
    }
}
