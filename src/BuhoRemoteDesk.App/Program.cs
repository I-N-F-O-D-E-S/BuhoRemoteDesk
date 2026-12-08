using BuhoRemoteDesk.App.Forms;
using BuhoRemoteDesk.Infrastructure.RemoteControl;
using BuhoRemoteDesk.Infrastructure.Rest;
using BuhoRemoteDesk.Infrastructure.SystemInfo;

namespace BuhoRemoteDesk.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var systemInfoCollector = new WindowsSystemInfoCollector();
        var restTelemetryService = new RestTelemetryService();
        var screenCaptureService = new GdiScreenCaptureService();
        var inputInjectorService = new Win32InputInjectorService();
        var hostServer = new TcpRemoteHostServer(screenCaptureService, inputInjectorService);

        Application.Run(new MainForm(systemInfoCollector, restTelemetryService, hostServer));
    }
}
