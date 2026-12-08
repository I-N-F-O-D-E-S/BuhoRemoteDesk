using BuhoRemoteDesk.App.Forms;
using BuhoRemoteDesk.Infrastructure.Configuration;
using BuhoRemoteDesk.Infrastructure.PeerDirectory;
using BuhoRemoteDesk.Infrastructure.RemoteControl;
using BuhoRemoteDesk.Infrastructure.Rest;
using BuhoRemoteDesk.Infrastructure.SystemIntegration;
using BuhoRemoteDesk.Infrastructure.SystemInfo;

namespace BuhoRemoteDesk.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        bool startMinimized = args.Any(a =>
            string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));

        var settingsService = new JsonSettingsService();
        var windowsIntegrationService = new WindowsIntegrationService();
        var peerDirectoryService = new RestPeerDirectoryService();
        var systemInfoCollector = new WindowsSystemInfoCollector();
        var restTelemetryService = new RestTelemetryService();
        var screenCaptureService = new GdiScreenCaptureService();
        var inputInjectorService = new Win32InputInjectorService();
        var hostServer = new TcpRemoteHostServer(screenCaptureService, inputInjectorService);

        Application.Run(new MainForm(
            settingsService,
            windowsIntegrationService,
            peerDirectoryService,
            systemInfoCollector,
            restTelemetryService,
            hostServer,
            startMinimized));
    }
}
