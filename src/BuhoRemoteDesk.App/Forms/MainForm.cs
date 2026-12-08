using System.Drawing;
using System.Text.Json;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;
using BuhoRemoteDesk.Infrastructure.Configuration;
using BuhoRemoteDesk.Infrastructure.RemoteControl;

namespace BuhoRemoteDesk.App.Forms;

/// <summary>
/// Ventana principal de BuhoRemoteDesk con diseño corporativo Blanco y Naranja organizado por zonas:
/// 1. Control Remoto (Anfitrión + Visor)
/// 2. Equipo y Telemetría REST
/// 3. Configuración, Seguridad e Instalación
/// 4. Registro de Actividad
/// </summary>
public sealed class MainForm : Form
{
    private static readonly JsonSerializerOptions PrettyJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    // Paleta Corporativa Blanco & Naranja
    private static readonly Color BgPage = Color.FromArgb(248, 250, 252);       // #F8FAFC
    private static readonly Color BgSurface = Color.White;                      // #FFFFFF
    private static readonly Color BgSoft = Color.FromArgb(241, 245, 249);       // #F1F5F9
    private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);  // #E2E8F0
    private static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);     // #0F172A
    private static readonly Color TextSecondary = Color.FromArgb(100, 116, 139);// #64748B
    private static readonly Color OrangePrimary = Color.FromArgb(234, 88, 12);  // #EA580C
    private static readonly Color OrangeSoft = Color.FromArgb(255, 247, 237);   // #FFF7ED
    private static readonly Color GreenSuccess = Color.FromArgb(22, 163, 74);   // #16A34A
    private static readonly Color RedDanger = Color.FromArgb(220, 38, 38);      // #DC2626

    private readonly ISettingsService _settingsService;
    private readonly IWindowsIntegrationService _windowsIntegration;
    private readonly IPeerDirectoryService _peerDirectoryService;
    private readonly ISystemInfoCollector _systemInfoCollector;
    private readonly IRestTelemetryService _restTelemetryService;
    private readonly IRemoteHostServer _hostServer;
    private readonly bool _startMinimized;

    private AppSettings _settings;
    private string _activePin;
    private bool _pinVisible;
    private bool _allowExit;
    private PcSystemInfo? _lastCollectedInfo;
    private readonly System.Windows.Forms.Timer _autoSendTimer;
    private readonly System.Windows.Forms.Timer _directoryHeartbeatTimer;

    // Navigation & Shell
    private readonly List<Button> _navButtons = [];
    private Label _lblZoneTitle = null!;
    private Label _lblZoneSubtitle = null!;
    private Label _lblTopStatusPill = null!;
    private Label _lblSidebarDisplayName = null!;
    private Label _lblSidebarStatus = null!;
    private Panel _contentHost = null!;
    private Panel _pnlZoneRemote = null!;
    private Panel _pnlZoneSystemRest = null!;
    private Panel _pnlZoneChat = null!;
    private Panel _pnlZoneSettings = null!;
    private Panel _pnlZoneLogs = null!;

    // Zona Chat (Anfitrión)
    private ListBox _lstHostChat = null!;
    private TextBox _txtHostChatInput = null!;

    // Tray
    private NotifyIcon _trayIcon = null!;

    // Zona 1: Control Remoto
    private Label _lblRemoteDisplayName = null!;
    private Label _lblSessionId = null!;
    private Label _lblPinValue = null!;
    private Button _btnTogglePinVisibility = null!;
    private Button _btnRegenPin = null!;
    private Button _btnToggleHost = null!;
    private Label _lblHostStateDetail = null!;

    private TextBox _txtRemoteIp = null!;
    private TextBox _txtRemotePort = null!;
    private TextBox _txtRemoteSessionId = null!;
    private TextBox _txtRemotePin = null!;
    private CheckBox _chkDirectIpMode = null!;
    private Panel _pnlDirectIpFields = null!;
    private Button _btnConnectRemote = null!;

    // Zona 2: Equipo & REST
    private Label _lblSysMachine = null!;
    private Label _lblSysOs = null!;
    private Label _lblSysCpu = null!;
    private Label _lblSysRam = null!;
    private Label _lblSysDiskNet = null!;
    private TextBox _txtRestUrl = null!;
    private TextBox _txtApiKeyHeader = null!;
    private TextBox _txtApiKeyValue = null!;
    private TextBox _txtBearerToken = null!;
    private NumericUpDown _numAutoInterval = null!;
    private Button _btnCollectInfo = null!;
    private Button _btnSendRest = null!;
    private Label _lblRestStatus = null!;
    private TextBox _txtJsonPreview = null!;

    // Zona 3: Configuración
    private TextBox _txtCfgDisplayName = null!;
    private TextBox _txtCfgPin = null!;
    private CheckBox _chkCfgUsePermanentPin = null!;
    private CheckBox _chkCfgShowPin = null!;
    private TextBox _txtCfgPort = null!;
    private NumericUpDown _numCfgQuality = null!;
    private NumericUpDown _numCfgFps = null!;
    private CheckBox _chkCfgProtectPin = null!;
    private CheckBox _chkCfgMinimizeTray = null!;
    private CheckBox _chkCfgAutoStartHost = null!;
    private CheckBox _chkCfgStartWithWindows = null!;
    private TextBox _txtCfgDirectoryUrl = null!;
    private TextBox _txtCfgDirectoryApiKey = null!;
    private Label _lblInstallState = null!;
    private Button _btnInstallApp = null!;
    private Button _btnUninstallApp = null!;

    // Zona 4: Logs
    private ListBox _lstActivityLog = null!;

    public MainForm(
        ISettingsService settingsService,
        IWindowsIntegrationService windowsIntegration,
        IPeerDirectoryService peerDirectoryService,
        ISystemInfoCollector systemInfoCollector,
        IRestTelemetryService restTelemetryService,
        IRemoteHostServer hostServer,
        bool startMinimized = false)
    {
        _settingsService = settingsService;
        _windowsIntegration = windowsIntegration;
        _peerDirectoryService = peerDirectoryService;
        _systemInfoCollector = systemInfoCollector;
        _restTelemetryService = restTelemetryService;
        _hostServer = hostServer;
        _startMinimized = startMinimized;

        _settings = _settingsService.Load();
        _settings.StartWithWindows = _windowsIntegration.IsStartupEnabled();
        _activePin = _settings.UsePermanentPin && !string.IsNullOrWhiteSpace(_settings.PermanentPin)
            ? _settings.PermanentPin
            : JsonSettingsService.GeneratePin();

        _autoSendTimer = new System.Windows.Forms.Timer();
        _autoSendTimer.Tick += async (_, _) => await CollectAndSendRestAsync();

        _directoryHeartbeatTimer = new System.Windows.Forms.Timer { Interval = 45_000 };
        _directoryHeartbeatTimer.Tick += async (_, _) => await RegisterPeerInDirectoryAsync(isOnline: true);

        InitializeShell();
        InitializeTray();
        WireHostEvents();
        ApplySettingsToUi();
        SwitchZone("remote", "Control Remoto", "Comparte el acceso a este equipo o conéctate a otra PC");

        Load += async (_, _) =>
        {
            await CollectSystemInfoAsync();
            if (_settings.AutoStartHostOnLaunch)
            {
                await StartHostServerAsync();
            }

            if (_startMinimized)
            {
                HideToTray(showBalloon: false);
            }
        };

        FormClosing += MainForm_FormClosing;
    }

    private void InitializeShell()
    {
        Text = "BuhoRemoteDesk";
        Size = new Size(1160, 760);
        MinimumSize = new Size(980, 660);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgPage;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);

        // Sidebar izquierdo
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 230,
            BackColor = BgSurface,
            Padding = new Padding(0)
        };
        sidebar.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
        };

        // Marca en Sidebar (carga logo-infodes si existe en raíz o salida)
        var brandPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 82,
            BackColor = BgSurface,
            Padding = new Padding(18, 16, 16, 12)
        };

        var logoImage = TryLoadInfodesLogo();
        if (logoImage is not null)
        {
            var picLogo = new PictureBox
            {
                Image = logoImage,
                Location = new Point(16, 16),
                Size = new Size(42, 42),
                SizeMode = PictureBoxSizeMode.Zoom
            };
            brandPanel.Controls.Add(picLogo);
        }
        else
        {
            var brandBadge = new Panel
            {
                Location = new Point(18, 18),
                Size = new Size(34, 34),
                BackColor = OrangePrimary
            };
            var lblBadgeText = new Label
            {
                Text = "BR",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold)
            };
            brandBadge.Controls.Add(lblBadgeText);
            brandPanel.Controls.Add(brandBadge);
        }

        var lblBrandTitle = new Label
        {
            Text = "BuhoRemoteDesk",
            Location = new Point(66, 16),
            AutoSize = true,
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = TextPrimary
        };
        var lblBrandSub = new Label
        {
            Text = "INFODES · Soporte",
            Location = new Point(66, 37),
            AutoSize = true,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = TextSecondary
        };
        brandPanel.Controls.AddRange([lblBrandTitle, lblBrandSub]);

        // Navegación por zonas
        var navContainer = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12, 10, 12, 10)
        };

        var btnNavLogs = CreateNavButton("Registro de Actividad", "logs",
            "Historial de conexiones, seguridad y envíos REST");
        var btnNavSettings = CreateNavButton("Configuración", "settings",
            "Identidad visible, PIN permanente, bloqueo e inicio con Windows");
        var btnNavChat = CreateNavButton("Chat en Vivo", "chat",
            "Conversación en tiempo real con el técnico conectado");
        var btnNavRest = CreateNavButton("Equipo y REST", "rest",
            "Inventario completo de hardware/red y envío a servicio REST");
        var btnNavRemote = CreateNavButton("Control Remoto", "remote",
            "Comparte el acceso a este equipo o conéctate a otra PC");

        navContainer.Controls.AddRange([btnNavLogs, btnNavSettings, btnNavChat, btnNavRest, btnNavRemote]);

        // Pie de Sidebar
        var sidebarFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 72,
            BackColor = BgSoft,
            Padding = new Padding(16, 12, 16, 12)
        };
        sidebarFooter.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawLine(pen, 0, 0, sidebarFooter.Width, 0);
        };
        _lblSidebarDisplayName = new Label
        {
            Text = _settings.DisplayName,
            Location = new Point(16, 14),
            Size = new Size(196, 20),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = TextPrimary,
            AutoEllipsis = true
        };
        _lblSidebarStatus = new Label
        {
            Text = "● Servidor detenido",
            Location = new Point(16, 36),
            Size = new Size(196, 20),
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = TextSecondary
        };
        sidebarFooter.Controls.AddRange([_lblSidebarDisplayName, _lblSidebarStatus]);

        sidebar.Controls.Add(navContainer);
        sidebar.Controls.Add(sidebarFooter);
        sidebar.Controls.Add(brandPanel);

        // Header superior del área principal
        var topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 76,
            BackColor = BgSurface,
            Padding = new Padding(26, 14, 26, 12)
        };
        topBar.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
        };

        _lblZoneTitle = new Label
        {
            Location = new Point(26, 14),
            AutoSize = true,
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            ForeColor = TextPrimary
        };
        _lblZoneSubtitle = new Label
        {
            Location = new Point(26, 42),
            AutoSize = true,
            Font = new Font("Segoe UI", 9f),
            ForeColor = TextSecondary
        };
        _lblTopStatusPill = new Label
        {
            Text = "Sin conexión activa",
            AutoSize = false,
            Size = new Size(190, 30),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(topBar.Width - 216, 22),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = BgSoft,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
        };
        topBar.Controls.AddRange([_lblZoneTitle, _lblZoneSubtitle, _lblTopStatusPill]);

        // Host de Zonas
        _contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgPage,
            Padding = new Padding(24)
        };

        _pnlZoneRemote = BuildZoneRemote();
        _pnlZoneSystemRest = BuildZoneSystemRest();
        _pnlZoneChat = BuildZoneChat();
        _pnlZoneSettings = BuildZoneSettings();
        _pnlZoneLogs = BuildZoneLogs();

        _contentHost.Controls.AddRange([_pnlZoneRemote, _pnlZoneSystemRest, _pnlZoneChat, _pnlZoneSettings, _pnlZoneLogs]);

        var rightMain = new Panel { Dock = DockStyle.Fill };
        rightMain.Controls.Add(_contentHost);
        rightMain.Controls.Add(topBar);

        Controls.Add(rightMain);
        Controls.Add(sidebar);
    }

    private Button CreateNavButton(string title, string zoneKey, string subtitle)
    {
        var btn = new Button
        {
            Text = "   " + title,
            Tag = (zoneKey, title, subtitle),
            Dock = DockStyle.Top,
            Height = 44,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = BgSurface,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 0, 6)
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = OrangeSoft;
        btn.Click += (_, _) =>
        {
            if (zoneKey == "settings" && _settings.ProtectWithPin && !VerifyPinIfProtected("desbloquear la configuración"))
            {
                return;
            }
            SwitchZone(zoneKey, title, subtitle);
        };
        _navButtons.Add(btn);
        return btn;
    }

    private void SwitchZone(string zoneKey, string title, string subtitle)
    {
        _lblZoneTitle.Text = title;
        _lblZoneSubtitle.Text = subtitle;

        _pnlZoneRemote.Visible = zoneKey == "remote";
        _pnlZoneSystemRest.Visible = zoneKey == "rest";
        _pnlZoneChat.Visible = zoneKey == "chat";
        _pnlZoneSettings.Visible = zoneKey == "settings";
        _pnlZoneLogs.Visible = zoneKey == "logs";

        foreach (var btn in _navButtons)
        {
            var tag = ((string Key, string Title, string Sub))btn.Tag!;
            bool active = tag.Key == zoneKey;
            btn.BackColor = active ? OrangeSoft : BgSurface;
            btn.ForeColor = active ? OrangePrimary : TextSecondary;
            btn.Font = new Font("Segoe UI", 9.5f, active ? FontStyle.Bold : FontStyle.Regular);
        }
    }

    private Panel BuildZoneRemote()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = BgPage
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

        // Card Izquierda: Anfitrión
        var hostCard = CreateCard("Este Equipo (Acceso Entrante)", "Permite que otro técnico se conecte usando tu ID y PIN");
        hostCard.Margin = new Padding(0, 0, 12, 0);
        var hostBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 68, 22, 20) };

        var lblNameCap = CreateFieldLabel("NOMBRE VISIBLE", new Point(22, 74));
        _lblRemoteDisplayName = new Label
        {
            Location = new Point(22, 94),
            Size = new Size(340, 24),
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = TextPrimary
        };

        var lblIdCap = CreateFieldLabel("ID DE SESIÓN", new Point(22, 134));
        _lblSessionId = new Label
        {
            Location = new Point(22, 154),
            AutoSize = true,
            Font = new Font("Consolas", 20f, FontStyle.Bold),
            ForeColor = OrangePrimary
        };
        var btnCopyId = CreateSecondaryButton("Copiar ID", new Point(236, 156), new Size(92, 30));
        btnCopyId.Click += (_, _) =>
        {
            Clipboard.SetText(_settings.SessionId);
            AppendLog("Acceso", "ID de sesión copiado al portapapeles.");
        };

        var lblPinCap = CreateFieldLabel("PIN DE ACCESO", new Point(22, 206));
        _lblPinValue = new Label
        {
            Location = new Point(22, 226),
            AutoSize = true,
            Font = new Font("Consolas", 17f, FontStyle.Bold),
            ForeColor = TextPrimary
        };
        _btnTogglePinVisibility = CreateSecondaryButton("Mostrar", new Point(150, 226), new Size(76, 30));
        _btnTogglePinVisibility.Click += (_, _) =>
        {
            _pinVisible = !_pinVisible;
            RefreshPinLabel();
        };

        var btnCopyPin = CreateSecondaryButton("Copiar", new Point(232, 226), new Size(72, 30));
        btnCopyPin.Click += (_, _) =>
        {
            Clipboard.SetText(_activePin);
            AppendLog("Acceso", "PIN copiado al portapapeles.");
        };

        _btnRegenPin = CreateSecondaryButton("Nuevo PIN", new Point(310, 226), new Size(88, 30));
        _btnRegenPin.Click += (_, _) =>
        {
            if (_settings.ProtectWithPin && !VerifyPinIfProtected("regenerar el PIN de acceso"))
            {
                return;
            }
            _activePin = JsonSettingsService.GeneratePin();
            _hostServer.Pin = _activePin;
            if (_settings.UsePermanentPin)
            {
                _settings.PermanentPin = _activePin;
                _settingsService.Save(_settings);
                _txtCfgPin.Text = _activePin;
            }
            RefreshPinLabel();
            AppendLog("Seguridad", "Se generó un nuevo PIN de acceso.");
        };

        _btnToggleHost = CreatePrimaryButton("Iniciar Servidor Anfitrión", new Point(22, 286), new Size(230, 40));
        _btnToggleHost.Click += async (_, _) => await ToggleHostServerAsync();

        _lblHostStateDetail = new Label
        {
            Text = "El servicio de acceso remoto está detenido.",
            Location = new Point(22, 338),
            Size = new Size(370, 40),
            ForeColor = TextSecondary
        };

        hostBody.Controls.AddRange([
            lblNameCap, _lblRemoteDisplayName,
            lblIdCap, _lblSessionId, btnCopyId,
            lblPinCap, _lblPinValue, _btnTogglePinVisibility, btnCopyPin, _btnRegenPin,
            _btnToggleHost, _lblHostStateDetail
        ]);
        hostCard.Controls.Add(hostBody);

        // Card Derecha: Visor (Conexión por ID como AnyDesk)
        var viewerCard = CreateCard("Conectar a Otra PC", "Ingresa el ID de sesión y el PIN del equipo remoto");
        viewerCard.Margin = new Padding(12, 0, 0, 0);
        var viewerBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 68, 22, 20) };

        var lblRemId = CreateFieldLabel("ID DE SESIÓN REMOTO", new Point(22, 74));
        _txtRemoteSessionId = CreateInputTextBox(string.Empty, new Point(22, 96), 250);
        _txtRemoteSessionId.Font = new Font("Consolas", 11f, FontStyle.Bold);

        var lblRemPin = CreateFieldLabel("PIN DE ACCESO", new Point(284, 74));
        _txtRemotePin = CreateInputTextBox(string.Empty, new Point(284, 96), 96);
        _txtRemotePin.Font = new Font("Consolas", 11f, FontStyle.Bold);

        _chkDirectIpMode = new CheckBox
        {
            Text = "Conexión directa por IP/Puerto (sin servidor de directorio)",
            Location = new Point(22, 138),
            AutoSize = true,
            ForeColor = TextSecondary
        };

        _pnlDirectIpFields = new Panel
        {
            Location = new Point(22, 166),
            Size = new Size(364, 56),
            Visible = false
        };
        var lblIp = CreateFieldLabel("DIRECCIÓN IP O HOSTNAME", new Point(0, 0));
        _txtRemoteIp = CreateInputTextBox("127.0.0.1", new Point(0, 20), 250);
        var lblPort = CreateFieldLabel("PUERTO", new Point(262, 0));
        _txtRemotePort = CreateInputTextBox("7070", new Point(262, 20), 96);
        _pnlDirectIpFields.Controls.AddRange([lblIp, _txtRemoteIp, lblPort, _txtRemotePort]);

        _chkDirectIpMode.CheckedChanged += (_, _) => _pnlDirectIpFields.Visible = _chkDirectIpMode.Checked;

        _btnConnectRemote = CreatePrimaryButton("Conectar por ID", new Point(22, 232), new Size(230, 40));
        _btnConnectRemote.Click += async (_, _) => await ConnectToRemoteAsync();

        var lblTip = new Label
        {
            Text = "La aplicación consultará el ID en el Directorio REST para obtener la IP y puerto automáticamente.",
            Location = new Point(22, 286),
            Size = new Size(364, 42),
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 8.5f)
        };

        viewerBody.Controls.AddRange([
            lblRemId, _txtRemoteSessionId, lblRemPin, _txtRemotePin,
            _chkDirectIpMode, _pnlDirectIpFields,
            _btnConnectRemote, lblTip
        ]);
        viewerCard.Controls.Add(viewerBody);

        grid.Controls.Add(hostCard, 0, 0);
        grid.Controls.Add(viewerCard, 1, 0);
        return grid;
    }

    private Panel BuildZoneSystemRest()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = BgPage
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 195));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // Card Superior: Resumen de Hardware
        var sysCard = CreateCard("Resumen del Equipo", "Información recolectada vía WMI y APIs del sistema");
        sysCard.Margin = new Padding(0, 0, 0, 14);
        var sysBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 66, 20, 12) };

        _lblSysMachine = new Label { Location = new Point(20, 70), Size = new Size(420, 22), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = TextPrimary };
        _lblSysOs = new Label { Location = new Point(450, 70), Size = new Size(380, 22), ForeColor = TextSecondary };
        _lblSysCpu = new Label { Location = new Point(20, 98), Size = new Size(420, 22), ForeColor = TextSecondary };
        _lblSysRam = new Label { Location = new Point(450, 98), Size = new Size(380, 22), ForeColor = TextSecondary };
        _lblSysDiskNet = new Label { Location = new Point(20, 126), Size = new Size(640, 22), ForeColor = TextSecondary };

        _btnCollectInfo = CreateSecondaryButton("Actualizar Inventario", new Point(680, 122), new Size(165, 32));
        _btnCollectInfo.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnCollectInfo.Click += async (_, _) => await CollectSystemInfoAsync();

        sysBody.Controls.AddRange([_lblSysMachine, _lblSysOs, _lblSysCpu, _lblSysRam, _lblSysDiskNet, _btnCollectInfo]);
        sysCard.Controls.Add(sysBody);

        // Card Inferior: Capa REST + JSON
        var restCard = CreateCard("Servicio REST de Telemetría", "Envía el inventario completo de la PC en formato JSON");
        var restBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 66, 20, 16) };

        var lblUrl = CreateFieldLabel("ENDPOINT REST (POST)", new Point(20, 70));
        _txtRestUrl = CreateInputTextBox(_settings.RestConfig.EndpointUrl, new Point(20, 90), 420);

        var lblHdr = CreateFieldLabel("HEADER API KEY", new Point(454, 70));
        _txtApiKeyHeader = CreateInputTextBox(_settings.RestConfig.ApiKeyHeaderName, new Point(454, 90), 130);

        var lblKey = CreateFieldLabel("VALOR API KEY", new Point(596, 70));
        _txtApiKeyValue = CreateInputTextBox(_settings.RestConfig.ApiKey, new Point(596, 90), 230);
        _txtApiKeyValue.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        var lblBearer = CreateFieldLabel("BEARER TOKEN (OPCIONAL)", new Point(20, 126));
        _txtBearerToken = CreateInputTextBox(_settings.RestConfig.BearerToken, new Point(20, 146), 310);

        var lblAuto = CreateFieldLabel("AUTO-ENVÍO (SEG)", new Point(344, 126));
        _numAutoInterval = new NumericUpDown
        {
            Location = new Point(344, 146),
            Width = 96,
            Minimum = 0,
            Maximum = 3600,
            Value = _settings.RestConfig.AutoSendIntervalSeconds,
            BackColor = BgSurface,
            ForeColor = TextPrimary
        };
        _numAutoInterval.ValueChanged += (_, _) => ConfigureAutoSendTimer();

        _btnSendRest = CreatePrimaryButton("Enviar Info a Servicio REST", new Point(454, 142), new Size(215, 34));
        _btnSendRest.Click += async (_, _) => await CollectAndSendRestAsync();

        var btnCopyJson = CreateSecondaryButton("Copiar JSON", new Point(680, 142), new Size(115, 34));
        btnCopyJson.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_txtJsonPreview.Text))
            {
                Clipboard.SetText(_txtJsonPreview.Text);
                _lblRestStatus.Text = "JSON copiado al portapapeles.";
                _lblRestStatus.ForeColor = OrangePrimary;
            }
        };

        _lblRestStatus = new Label
        {
            Text = "Listo para enviar inventario al servicio REST.",
            Location = new Point(20, 186),
            Size = new Size(800, 22),
            ForeColor = TextSecondary
        };

        _txtJsonPreview = new TextBox
        {
            Location = new Point(20, 212),
            Size = new Size(810, 170),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            BackColor = BgSoft,
            ForeColor = TextPrimary,
            Font = new Font("Consolas", 8.5f),
            BorderStyle = BorderStyle.FixedSingle
        };

        restBody.Controls.AddRange([
            lblUrl, _txtRestUrl, lblHdr, _txtApiKeyHeader, lblKey, _txtApiKeyValue,
            lblBearer, _txtBearerToken, lblAuto, _numAutoInterval,
            _btnSendRest, btnCopyJson, _lblRestStatus, _txtJsonPreview
        ]);
        restCard.Controls.Add(restBody);

        layout.Controls.Add(sysCard, 0, 0);
        layout.Controls.Add(restCard, 0, 1);
        return layout;
    }

    private Panel BuildZoneSettings()
    {
        var scrollHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = BgPage
        };

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = BgPage
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

        // Card 1: Identidad y PIN
        var idCard = CreateCard("Identidad y PIN Permanente", "Define cómo se verá este equipo y su clave de acceso");
        idCard.Height = 290;
        idCard.Margin = new Padding(0, 0, 12, 14);
        var idBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 68, 20, 16) };

        var lblDName = CreateFieldLabel("NOMBRE VISIBLE DEL EQUIPO", new Point(20, 72));
        _txtCfgDisplayName = CreateInputTextBox(_settings.DisplayName, new Point(20, 92), 340);

        var lblPin = CreateFieldLabel("PIN PERMANENTE", new Point(20, 130));
        _txtCfgPin = CreateInputTextBox(_settings.PermanentPin, new Point(20, 150), 210);
        _txtCfgPin.UseSystemPasswordChar = true;

        _chkCfgShowPin = new CheckBox
        {
            Text = "Mostrar PIN",
            Location = new Point(242, 152),
            AutoSize = true,
            ForeColor = TextSecondary
        };
        _chkCfgShowPin.CheckedChanged += (_, _) => _txtCfgPin.UseSystemPasswordChar = !_chkCfgShowPin.Checked;

        _chkCfgUsePermanentPin = new CheckBox
        {
            Text = "Usar siempre este PIN permanente",
            Location = new Point(20, 186),
            AutoSize = true,
            ForeColor = TextPrimary
        };

        var lblPort = CreateFieldLabel("PUERTO TCP", new Point(20, 220));
        _txtCfgPort = CreateInputTextBox(_settings.HostPort.ToString(), new Point(20, 240), 90);

        var lblQual = CreateFieldLabel("CALIDAD JPEG", new Point(126, 220));
        _numCfgQuality = new NumericUpDown { Location = new Point(126, 240), Width = 80, Minimum = 20, Maximum = 95, Value = _settings.JpegQuality };

        var lblFps = CreateFieldLabel("FPS", new Point(222, 220));
        _numCfgFps = new NumericUpDown { Location = new Point(222, 240), Width = 70, Minimum = 5, Maximum = 30, Value = _settings.TargetFps };

        idBody.Controls.AddRange([
            lblDName, _txtCfgDisplayName,
            lblPin, _txtCfgPin, _chkCfgShowPin, _chkCfgUsePermanentPin,
            lblPort, _txtCfgPort, lblQual, _numCfgQuality, lblFps, _numCfgFps
        ]);
        idCard.Controls.Add(idBody);

        // Card 2: Seguridad Anti-Manipulación
        var secCard = CreateCard("Protección y Bandeja del Sistema", "Evita que terceros cierren o manipulen la aplicación");
        secCard.Height = 290;
        secCard.Margin = new Padding(12, 0, 0, 14);
        var secBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 68, 20, 16) };

        _chkCfgProtectPin = new CheckBox
        {
            Text = "Bloquear cierre, cambios y detención del servidor con PIN",
            Location = new Point(20, 76),
            Size = new Size(360, 40),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };

        var lblProtectHint = new Label
        {
            Text = "Si está activo, nadie podrá cerrar la aplicación desde la bandeja, detener el anfitrión ni entrar a Configuración sin ingresar el PIN.",
            Location = new Point(20, 118),
            Size = new Size(360, 44),
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 8.5f)
        };

        _chkCfgMinimizeTray = new CheckBox
        {
            Text = "Minimizar a la bandeja del sistema (System Tray) al cerrar",
            Location = new Point(20, 174),
            Size = new Size(360, 26),
            ForeColor = TextPrimary
        };

        _chkCfgAutoStartHost = new CheckBox
        {
            Text = "Iniciar servidor anfitrión automáticamente al abrir",
            Location = new Point(20, 206),
            Size = new Size(360, 26),
            ForeColor = TextPrimary
        };

        secBody.Controls.AddRange([_chkCfgProtectPin, lblProtectHint, _chkCfgMinimizeTray, _chkCfgAutoStartHost]);
        secCard.Controls.Add(secBody);

        // Card 3: Inicio con Windows, Directorio & Instalación (ocupa 2 columnas)
        var winCard = CreateCard("Directorio por ID, Inicio con Windows e Instalación", "Configura el servidor de directorio REST y ejecución persistente");
        winCard.Height = 255;
        winCard.Margin = new Padding(0, 0, 0, 14);
        var winBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 68, 20, 16) };

        var lblDirUrl = CreateFieldLabel("URL BASE API DIRECTORIO (CAPROVER / PYTHON)", new Point(20, 72));
        _txtCfgDirectoryUrl = CreateInputTextBox(_settings.DirectoryBaseUrl, new Point(20, 92), 410);

        var lblDirKey = CreateFieldLabel("API KEY DIRECTORIO (OPCIONAL)", new Point(446, 72));
        _txtCfgDirectoryApiKey = CreateInputTextBox(_settings.DirectoryApiKey, new Point(446, 92), 260);

        _chkCfgStartWithWindows = new CheckBox
        {
            Text = "Iniciar automáticamente con Windows (en segundo plano en la bandeja)",
            Location = new Point(20, 130),
            Size = new Size(520, 24),
            ForeColor = TextPrimary
        };

        _lblInstallState = new Label
        {
            Location = new Point(20, 162),
            Size = new Size(760, 22),
            ForeColor = TextSecondary
        };

        var btnSaveSettings = CreatePrimaryButton("Guardar Toda la Configuración", new Point(20, 196), new Size(235, 38));
        btnSaveSettings.Click += (_, _) => SaveSettingsFromUi();

        _btnInstallApp = CreateSecondaryButton("Instalar en el Equipo + Auto-inicio", new Point(270, 196), new Size(245, 38));
        _btnInstallApp.Click += (_, _) => InstallApplicationAction();

        _btnUninstallApp = CreateSecondaryButton("Desinstalar", new Point(528, 196), new Size(120, 38));
        _btnUninstallApp.ForeColor = RedDanger;
        _btnUninstallApp.Click += (_, _) => UninstallApplicationAction();

        winBody.Controls.AddRange([
            lblDirUrl, _txtCfgDirectoryUrl, lblDirKey, _txtCfgDirectoryApiKey,
            _chkCfgStartWithWindows, _lblInstallState, btnSaveSettings, _btnInstallApp, _btnUninstallApp
        ]);
        winCard.Controls.Add(winBody);

        stack.Controls.Add(idCard, 0, 0);
        stack.Controls.Add(secCard, 1, 0);
        stack.Controls.Add(winCard, 0, 1);
        stack.SetColumnSpan(winCard, 2);

        scrollHost.Controls.Add(stack);
        return scrollHost;
    }

    private Panel BuildZoneLogs()
    {
        var card = CreateCard("Registro de Actividad", "Eventos recientes del servidor anfitrión, seguridad y capa REST");
        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 68, 20, 20) };

        var btnClear = CreateSecondaryButton("Limpiar Registro", new Point(20, 72), new Size(140, 32));
        btnClear.Click += (_, _) => _lstActivityLog.Items.Clear();

        _lstActivityLog = new ListBox
        {
            Location = new Point(20, 114),
            Size = new Size(800, 420),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = BgSoft,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9f)
        };

        body.Controls.AddRange([btnClear, _lstActivityLog]);
        card.Controls.Add(body);
        return card;
    }

    private Panel BuildZoneChat()
    {
        var card = CreateCard("Chat en Vivo de la Sesión", "Comunícate en tiempo real con el técnico conectado (persistido en API)");
        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 68, 20, 20) };

        _lstHostChat = new ListBox
        {
            Location = new Point(20, 74),
            Size = new Size(800, 410),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = BgSoft,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 9.5f)
        };

        _txtHostChatInput = new TextBox
        {
            Location = new Point(20, 496),
            Size = new Size(680, 34),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 10f)
        };
        _txtHostChatInput.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendHostChatAsync();
            }
        };

        var btnSendHostChat = CreatePrimaryButton("Enviar Mensaje", new Point(712, 494), new Size(108, 34));
        btnSendHostChat.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        btnSendHostChat.Click += async (_, _) => await SendHostChatAsync();

        body.Controls.AddRange([_lstHostChat, _txtHostChatInput, btnSendHostChat]);
        card.Controls.Add(body);
        return card;
    }

    private async Task SendHostChatAsync()
    {
        string text = _txtHostChatInput.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        _txtHostChatInput.Clear();
        _lstHostChat.Items.Add($"[{DateTime.Now:HH:mm}] Yo ({_settings.DisplayName}): {text}");
        _lstHostChat.TopIndex = Math.Max(0, _lstHostChat.Items.Count - 1);

        await _hostServer.SendChatMessageAsync(_settings.DisplayName, text);

        if (!string.IsNullOrWhiteSpace(_settings.DirectoryBaseUrl))
        {
            try
            {
                await _peerDirectoryService.PersistChatMessageAsync(
                    _settings.DirectoryBaseUrl,
                    _settings.DirectoryApiKey,
                    new ChatMessageDto
                    {
                        SessionId = _settings.SessionId,
                        SenderName = _settings.DisplayName,
                        Message = text,
                        SentAtUtc = DateTimeOffset.UtcNow
                    });
            }
            catch
            {
                // Ignorar si la API está temporalmente fuera de línea
            }
        }
    }

    private static Image? TryLoadInfodesLogo()
    {
        string[] extensions = [".png", ".jpg", ".jpeg", ".bmp", ".ico"];
        string[] searchDirs =
        [
            AppContext.BaseDirectory,
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..")),
            Directory.GetCurrentDirectory()
        ];

        foreach (string dir in searchDirs)
        {
            foreach (string ext in extensions)
            {
                string candidate = Path.Combine(dir, $"logo-infodes{ext}");
                if (File.Exists(candidate))
                {
                    try
                    {
                        return Image.FromFile(candidate);
                    }
                    catch
                    {
                        // Intentar siguiente formato
                    }
                }
            }
        }
        return null;
    }

    private void InitializeTray()
    {
        var trayMenu = new ContextMenuStrip();
        var itemOpen = new ToolStripMenuItem("Abrir BuhoRemoteDesk");
        itemOpen.Click += (_, _) => RestoreFromTray();

        var itemExit = new ToolStripMenuItem("Salir completamente");
        itemExit.Click += (_, _) => RequestFullExit();

        trayMenu.Items.Add(itemOpen);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(itemExit);

        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = $"BuhoRemoteDesk ({_settings.DisplayName})",
            ContextMenuStrip = trayMenu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void WireHostEvents()
    {
        _hostServer.StatusChanged += (_, msg) => AppendLog("Servidor", msg);

        _hostServer.ClientConnected += (_, client) =>
        {
            AppendLog("Conexión", $"Visor conectado: {client}");
            _ = SendSessionWebhookAsync("connected", client);
        };

        _hostServer.ClientDisconnected += (_, client) =>
        {
            AppendLog("Conexión", $"Visor desconectado: {client}");
            _ = SendSessionWebhookAsync("disconnected", client);
        };

        _hostServer.ChatMessageReceived += (_, chat) =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                if (IsDisposed) return;
                _lstHostChat.Items.Add($"[{chat.SentAtUtc.ToLocalTime():HH:mm}] {chat.SenderName}: {chat.Message}");
                _lstHostChat.TopIndex = Math.Max(0, _lstHostChat.Items.Count - 1);
            });
        };
    }

    private async Task SendSessionWebhookAsync(string eventType, string remoteClient)
    {
        if (string.IsNullOrWhiteSpace(_settings.DirectoryBaseUrl)) return;
        try
        {
            await _peerDirectoryService.SendSessionEventWebhookAsync(
                _settings.DirectoryBaseUrl,
                _settings.DirectoryApiKey,
                new SessionEventWebhookDto
                {
                    SessionId = _settings.SessionId,
                    HostDisplayName = _settings.DisplayName,
                    ViewerDisplayName = remoteClient,
                    EventType = eventType,
                    RemoteEndPoint = remoteClient,
                    OccurredAtUtc = DateTimeOffset.UtcNow
                });
        }
        catch
        {
            // No bloquear la sesión si el webhook externo falla
        }
    }

    private void ApplySettingsToUi()
    {
        _lblSidebarDisplayName.Text = _settings.DisplayName;
        _lblRemoteDisplayName.Text = _settings.DisplayName;
        _lblSessionId.Text = _settings.SessionId;
        RefreshPinLabel();

        _txtCfgDisplayName.Text = _settings.DisplayName;
        _txtCfgPin.Text = _settings.PermanentPin;
        _chkCfgUsePermanentPin.Checked = _settings.UsePermanentPin;
        _txtCfgPort.Text = _settings.HostPort.ToString();
        _numCfgQuality.Value = Math.Clamp(_settings.JpegQuality, 20, 95);
        _numCfgFps.Value = Math.Clamp(_settings.TargetFps, 5, 30);
        _chkCfgProtectPin.Checked = _settings.ProtectWithPin;
        _chkCfgMinimizeTray.Checked = _settings.MinimizeToTrayOnClose;
        _chkCfgAutoStartHost.Checked = _settings.AutoStartHostOnLaunch;
        _chkCfgStartWithWindows.Checked = _settings.StartWithWindows;
        _txtCfgDirectoryUrl.Text = _settings.DirectoryBaseUrl;
        _txtCfgDirectoryApiKey.Text = _settings.DirectoryApiKey;

        _hostServer.DisplayName = _settings.DisplayName;
        _hostServer.Pin = _activePin;
        _trayIcon.Text = $"BuhoRemoteDesk ({_settings.DisplayName})";

        RefreshInstallStatus();
    }

    private void RefreshPinLabel()
    {
        _lblPinValue.Text = _pinVisible ? _activePin : new string('•', Math.Max(6, _activePin.Length));
        _btnTogglePinVisibility.Text = _pinVisible ? "Ocultar" : "Mostrar";
    }

    private void RefreshInstallStatus()
    {
        bool installed = _windowsIntegration.IsInstalled();
        bool startup = _windowsIntegration.IsStartupEnabled();
        _lblInstallState.Text = installed
            ? $"Instalado en: {_windowsIntegration.InstallDirectory} | Inicio con Windows: {(startup ? "Activado" : "Desactivado")}"
            : $"Modo portable (no instalado). Ruta de instalación: {_windowsIntegration.InstallDirectory}";
        _btnUninstallApp.Enabled = installed;
    }

    private void SaveSettingsFromUi()
    {
        if (string.IsNullOrWhiteSpace(_txtCfgDisplayName.Text))
        {
            MessageBox.Show(this, "El nombre visible no puede estar vacío.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_chkCfgUsePermanentPin.Checked && _txtCfgPin.Text.Trim().Length < 4)
        {
            MessageBox.Show(this, "El PIN permanente debe tener al menos 4 caracteres.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!int.TryParse(_txtCfgPort.Text, out int port) || port < 1 || port > 65535)
        {
            MessageBox.Show(this, "Ingresa un puerto TCP válido (1 - 65535).", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _settings.DisplayName = _txtCfgDisplayName.Text.Trim();
        _settings.PermanentPin = _txtCfgPin.Text.Trim();
        _settings.UsePermanentPin = _chkCfgUsePermanentPin.Checked;
        _settings.HostPort = port;
        _settings.JpegQuality = (int)_numCfgQuality.Value;
        _settings.TargetFps = (int)_numCfgFps.Value;
        _settings.ProtectWithPin = _chkCfgProtectPin.Checked;
        _settings.MinimizeToTrayOnClose = _chkCfgMinimizeTray.Checked;
        _settings.AutoStartHostOnLaunch = _chkCfgAutoStartHost.Checked;
        _settings.StartWithWindows = _chkCfgStartWithWindows.Checked;
        _settings.DirectoryBaseUrl = _txtCfgDirectoryUrl.Text.Trim();
        _settings.DirectoryApiKey = _txtCfgDirectoryApiKey.Text.Trim();

        _settings.RestConfig.EndpointUrl = _txtRestUrl.Text.Trim();
        _settings.RestConfig.ApiKeyHeaderName = _txtApiKeyHeader.Text.Trim();
        _settings.RestConfig.ApiKey = _txtApiKeyValue.Text.Trim();
        _settings.RestConfig.BearerToken = _txtBearerToken.Text.Trim();
        _settings.RestConfig.AutoSendIntervalSeconds = (int)_numAutoInterval.Value;

        if (_settings.UsePermanentPin)
        {
            _activePin = _settings.PermanentPin;
        }

        _settingsService.Save(_settings);
        _windowsIntegration.SetStartupEnabled(_settings.StartWithWindows);
        ApplySettingsToUi();

        AppendLog("Configuración", "Configuración guardada correctamente.");
        MessageBox.Show(this, "Configuración guardada y aplicada.", "BuhoRemoteDesk", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void InstallApplicationAction()
    {
        try
        {
            SaveSettingsFromUi();
            string installedExe = _windowsIntegration.InstallApplication(enableStartup: true);
            _settings.StartWithWindows = true;
            _chkCfgStartWithWindows.Checked = true;
            _settingsService.Save(_settings);
            RefreshInstallStatus();
            AppendLog("Instalación", $"Aplicación instalada en {installedExe} con inicio automático.");
            MessageBox.Show(
                this,
                $"BuhoRemoteDesk instalado correctamente en:\n{installedExe}\n\nEl inicio automático con Windows ha sido activado.",
                "Instalación Completa",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Error durante la instalación: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void UninstallApplicationAction()
    {
        if (_settings.ProtectWithPin && !VerifyPinIfProtected("desinstalar la aplicación"))
        {
            return;
        }

        try
        {
            _windowsIntegration.UninstallApplication();
            _settings.StartWithWindows = false;
            _chkCfgStartWithWindows.Checked = false;
            _settingsService.Save(_settings);
            RefreshInstallStatus();
            AppendLog("Instalación", "Aplicación desinstalada y quitada del inicio de Windows.");
            MessageBox.Show(this, "Desinstalación completada.", "BuhoRemoteDesk", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Error al desinstalar: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ToggleHostServerAsync()
    {
        if (_hostServer.IsRunning)
        {
            if (_settings.ProtectWithPin && !VerifyPinIfProtected("detener el servidor anfitrión"))
            {
                return;
            }

            _directoryHeartbeatTimer.Stop();
            await RegisterPeerInDirectoryAsync(isOnline: false);
            await _hostServer.StopAsync();
            UpdateHostUiState(running: false);
            return;
        }

        await StartHostServerAsync();
    }

    private async Task StartHostServerAsync()
    {
        if (_hostServer.IsRunning) return;

        _hostServer.DisplayName = _settings.DisplayName;
        _hostServer.JpegQuality = _settings.JpegQuality;
        _hostServer.TargetFps = _settings.TargetFps;
        await _hostServer.StartAsync(_settings.HostPort, _settings.SessionId, _activePin);
        UpdateHostUiState(running: true);

        await RegisterPeerInDirectoryAsync(isOnline: true);
        _directoryHeartbeatTimer.Start();
    }

    private async Task RegisterPeerInDirectoryAsync(bool isOnline)
    {
        if (string.IsNullOrWhiteSpace(_settings.DirectoryBaseUrl))
        {
            return;
        }

        try
        {
            var entry = await _peerDirectoryService.RegisterPeerAsync(
                _settings.DirectoryBaseUrl,
                _settings.DirectoryApiKey,
                new PeerRegistrationRequest
                {
                    SessionId = _settings.SessionId,
                    DisplayName = _settings.DisplayName,
                    MachineName = Environment.MachineName,
                    IpAddress = _peerDirectoryService.GetLocalLanIpAddress(),
                    Port = _settings.HostPort,
                    IsOnline = isOnline
                });

            if (entry is not null && isOnline)
            {
                AppendLog("Directorio", $"Registrado en API ({entry.IpAddress}:{entry.Port})");
            }
        }
        catch
        {
            // No interrumpir el servidor local si la API externa está temporalmente inaccesible
        }
    }

    private void UpdateHostUiState(bool running)
    {
        if (running)
        {
            _btnToggleHost.Text = "Detener Servidor Anfitrión";
            _btnToggleHost.BackColor = RedDanger;
            _lblHostStateDetail.Text = $"Escuchando conexiones entrantes en el puerto TCP {_settings.HostPort}.";
            _lblSidebarStatus.Text = $"● En línea (:{_settings.HostPort})";
            _lblSidebarStatus.ForeColor = GreenSuccess;
            _lblTopStatusPill.Text = $"En línea · Puerto {_settings.HostPort}";
            _lblTopStatusPill.BackColor = Color.FromArgb(240, 253, 244);
            _lblTopStatusPill.ForeColor = GreenSuccess;
        }
        else
        {
            _btnToggleHost.Text = "Iniciar Servidor Anfitrión";
            _btnToggleHost.BackColor = OrangePrimary;
            _lblHostStateDetail.Text = "El servicio de acceso remoto está detenido.";
            _lblSidebarStatus.Text = "● Servidor detenido";
            _lblSidebarStatus.ForeColor = TextSecondary;
            _lblTopStatusPill.Text = "Servidor detenido";
            _lblTopStatusPill.BackColor = BgSoft;
            _lblTopStatusPill.ForeColor = TextSecondary;
        }
    }

    private async Task ConnectToRemoteAsync()
    {
        bool directIp = _chkDirectIpMode.Checked;
        string targetIp;
        int targetPort;

        if (!directIp && string.IsNullOrWhiteSpace(_txtRemoteSessionId.Text))
        {
            MessageBox.Show(this, "Ingresa el ID de Sesión del equipo remoto.", "Datos incompletos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (directIp && (string.IsNullOrWhiteSpace(_txtRemoteIp.Text) || !int.TryParse(_txtRemotePort.Text, out _)))
        {
            MessageBox.Show(this, "Ingresa una IP/Host y puerto válidos.", "Datos incompletos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _btnConnectRemote.Enabled = false;
        _btnConnectRemote.Text = directIp ? "Conectando..." : "Buscando ID...";

        var viewerClient = new TcpRemoteViewerClient();
        try
        {
            if (directIp)
            {
                targetIp = _txtRemoteIp.Text.Trim();
                targetPort = int.Parse(_txtRemotePort.Text.Trim());
            }
            else
            {
                var resolved = await _peerDirectoryService.ResolvePeerByIdAsync(
                    _settings.DirectoryBaseUrl,
                    _settings.DirectoryApiKey,
                    _txtRemoteSessionId.Text.Trim());

                if (resolved is null)
                {
                    await viewerClient.DisposeAsync();
                    MessageBox.Show(
                        this,
                        $"No se encontró el ID '{_txtRemoteSessionId.Text.Trim()}' en el Directorio ({_settings.DirectoryBaseUrl}).\n\nVerifica que el equipo remoto esté en línea o usa la conexión directa por IP.",
                        "ID no encontrado",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                targetIp = resolved.IpAddress;
                targetPort = resolved.Port;
                AppendLog("Directorio", $"ID {_txtRemoteSessionId.Text.Trim()} resuelto -> {targetIp}:{targetPort} ({resolved.DisplayName})");
            }

            _btnConnectRemote.Text = "Conectando...";
            var response = await viewerClient.ConnectAsync(
                targetIp,
                targetPort,
                new RemoteHandshakeRequest
                {
                    SessionId = _txtRemoteSessionId.Text.Trim(),
                    Pin = _txtRemotePin.Text.Trim(),
                    ViewerMachineName = _settings.DisplayName
                });

            if (!response.Accepted)
            {
                await viewerClient.DisposeAsync();
                MessageBox.Show(this, response.Message, "Acceso denegado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            AppendLog("Visor", $"Conectado a {response.HostMachineName} ({targetIp}:{targetPort})");
            var viewerForm = new RemoteViewerForm(
                viewerClient,
                string.IsNullOrWhiteSpace(response.HostMachineName) ? targetIp : response.HostMachineName,
                response.ScreenWidth,
                response.ScreenHeight,
                _txtRemoteSessionId.Text.Trim(),
                _settings.DisplayName,
                _peerDirectoryService,
                _settings.DirectoryBaseUrl,
                _settings.DirectoryApiKey);
            viewerForm.Show(this);
        }
        catch (Exception ex)
        {
            await viewerClient.DisposeAsync();
            MessageBox.Show(this, $"No se pudo conectar: {ex.Message}", "Error de conexión", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnConnectRemote.Enabled = true;
            _btnConnectRemote.Text = "Conectar por ID";
        }
    }

    private async Task CollectSystemInfoAsync()
    {
        _btnCollectInfo.Enabled = false;
        try
        {
            _lastCollectedInfo = await _systemInfoCollector.CollectAsync(_settings.SessionId);
            _lastCollectedInfo.DisplayName = _settings.DisplayName;

            double ramTotalGb = Math.Round(_lastCollectedInfo.Memory.TotalPhysicalBytes / (1024.0 * 1024 * 1024), 2);
            _lblSysMachine.Text = $"Equipo: {_lastCollectedInfo.DisplayName} ({_lastCollectedInfo.MachineName}) — Usuario: {_lastCollectedInfo.CurrentUser}";
            _lblSysOs.Text = $"SO: {_lastCollectedInfo.OsName} ({_lastCollectedInfo.OsArchitecture})";
            _lblSysCpu.Text = $"CPU: {_lastCollectedInfo.Processor.Name} ({_lastCollectedInfo.Processor.PhysicalCores}C/{_lastCollectedInfo.Processor.LogicalProcessors}T)";
            _lblSysRam.Text = $"RAM: {ramTotalGb} GB total ({_lastCollectedInfo.Memory.UsagePercentage}% en uso)";
            _lblSysDiskNet.Text = $"Discos detectados: {_lastCollectedInfo.Disks.Count} | Adaptadores de red: {_lastCollectedInfo.NetworkInterfaces.Count} | Monitores: {_lastCollectedInfo.Monitors.Count}";

            _txtJsonPreview.Text = JsonSerializer.Serialize(_lastCollectedInfo, PrettyJsonOptions);
        }
        catch (Exception ex)
        {
            _lblRestStatus.Text = $"Error recolectando inventario: {ex.Message}";
            _lblRestStatus.ForeColor = RedDanger;
        }
        finally
        {
            _btnCollectInfo.Enabled = true;
        }
    }

    private async Task CollectAndSendRestAsync()
    {
        _btnSendRest.Enabled = false;
        try
        {
            await CollectSystemInfoAsync();

            var config = new RestTelemetryConfig
            {
                EndpointUrl = _txtRestUrl.Text.Trim(),
                ApiKeyHeaderName = _txtApiKeyHeader.Text.Trim(),
                ApiKey = _txtApiKeyValue.Text.Trim(),
                BearerToken = _txtBearerToken.Text.Trim(),
                TimeoutSeconds = 15
            };

            _lblRestStatus.Text = "Enviando inventario al servicio REST...";
            _lblRestStatus.ForeColor = OrangePrimary;

            var result = await _restTelemetryService.SendSystemInfoAsync(_lastCollectedInfo!, config);
            if (result.Success)
            {
                _lblRestStatus.Text = $"[OK HTTP {result.StatusCode}] Enviado en {result.DurationMs} ms ({result.SentAtUtc.ToLocalTime():HH:mm:ss})";
                _lblRestStatus.ForeColor = GreenSuccess;
                AppendLog("REST", $"Inventario enviado correctamente (HTTP {result.StatusCode}, {result.DurationMs} ms).");
            }
            else
            {
                _lblRestStatus.Text = $"[ERROR] {result.ErrorMessage} ({result.DurationMs} ms)";
                _lblRestStatus.ForeColor = RedDanger;
                AppendLog("REST", $"Error enviando inventario: {result.ErrorMessage}");
            }
        }
        finally
        {
            _btnSendRest.Enabled = true;
        }
    }

    private void ConfigureAutoSendTimer()
    {
        int seconds = (int)_numAutoInterval.Value;
        _autoSendTimer.Stop();
        if (seconds > 0)
        {
            _autoSendTimer.Interval = seconds * 1000;
            _autoSendTimer.Start();
            _lblRestStatus.Text = $"Auto-envío REST activado cada {seconds}s.";
            _lblRestStatus.ForeColor = OrangePrimary;
        }
    }

    private bool VerifyPinIfProtected(string actionDescription)
    {
        if (!_settings.ProtectWithPin) return true;

        using var dlg = new PinPromptDialog($"Ingresa el PIN de seguridad para {actionDescription}:");
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return false;
        }

        if (!string.Equals(dlg.EnteredPin, _activePin, StringComparison.Ordinal))
        {
            AppendLog("Seguridad", $"Intento fallido de PIN al intentar {actionDescription}.");
            MessageBox.Show(this, "PIN incorrecto.", "Acceso denegado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        return true;
    }

    private async void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
        {
            if (_settings.MinimizeToTrayOnClose)
            {
                e.Cancel = true;
                HideToTray(showBalloon: true);
                return;
            }

            if (_settings.ProtectWithPin && !VerifyPinIfProtected("cerrar BuhoRemoteDesk"))
            {
                e.Cancel = true;
                return;
            }
        }

        _autoSendTimer.Stop();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        await _hostServer.DisposeAsync();
    }

    private void HideToTray(bool showBalloon)
    {
        Hide();
        ShowInTaskbar = false;
        if (showBalloon)
        {
            _trayIcon.ShowBalloonTip(2500, "BuhoRemoteDesk", "La aplicación sigue ejecutándose en segundo plano.", ToolTipIcon.Info);
        }
    }

    private void RestoreFromTray()
    {
        Show();
        ShowInTaskbar = true;
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void RequestFullExit()
    {
        if (_settings.ProtectWithPin && !VerifyPinIfProtected("salir completamente de BuhoRemoteDesk"))
        {
            return;
        }
        _allowExit = true;
        Close();
    }

    private void AppendLog(string category, string message)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            if (IsDisposed) return;
            _lstActivityLog.Items.Insert(0, $"[{DateTime.Now:HH:mm:ss}] [{category}] {message}");
            if (_lstActivityLog.Items.Count > 200)
            {
                _lstActivityLog.Items.RemoveAt(_lstActivityLog.Items.Count - 1);
            }
        });
    }

    // Helpers UI Blanco & Naranja
    private static Panel CreateCard(string title, string subtitle)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgSurface
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = BgSurface
        };
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var lblTitle = new Label
        {
            Text = title,
            Location = new Point(20, 10),
            AutoSize = true,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = TextPrimary
        };
        var lblSub = new Label
        {
            Text = subtitle,
            Location = new Point(20, 32),
            AutoSize = true,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = TextSecondary
        };
        header.Controls.AddRange([lblTitle, lblSub]);
        card.Controls.Add(header);
        return card;
    }

    private static Label CreateFieldLabel(string text, Point location) => new()
    {
        Text = text,
        Location = location,
        AutoSize = true,
        Font = new Font("Segoe UI", 8f, FontStyle.Bold),
        ForeColor = TextSecondary
    };

    private static TextBox CreateInputTextBox(string text, Point location, int width) => new()
    {
        Text = text,
        Location = location,
        Width = width,
        BackColor = BgSurface,
        ForeColor = TextPrimary,
        BorderStyle = BorderStyle.FixedSingle
    };

    private static Button CreatePrimaryButton(string text, Point location, Size size)
    {
        var btn = new Button
        {
            Text = text,
            Location = location,
            Size = size,
            BackColor = OrangePrimary,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(194, 65, 12);
        return btn;
    }

    private static Button CreateSecondaryButton(string text, Point location, Size size)
    {
        var btn = new Button
        {
            Text = text,
            Location = location,
            Size = size,
            BackColor = BgSoft,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };
        btn.FlatAppearance.BorderColor = BorderColor;
        btn.FlatAppearance.MouseOverBackColor = OrangeSoft;
        return btn;
    }
}
