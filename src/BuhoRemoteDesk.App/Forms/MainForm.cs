using System.Drawing;
using System.Security.Cryptography;
using System.Text.Json;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;
using BuhoRemoteDesk.Infrastructure.RemoteControl;

namespace BuhoRemoteDesk.App.Forms;

/// <summary>
/// Ventana principal de BuhoRemoteDesk:
/// - Panel Anfitrión (compartir escritorio con ID y PIN).
/// - Panel Visor (conectarse a otra PC y controlarla).
/// - Panel Información de la PC y Capa de envío a Servicio REST.
/// </summary>
public sealed class MainForm : Form
{
    private static readonly JsonSerializerOptions PrettyJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly ISystemInfoCollector _systemInfoCollector;
    private readonly IRestTelemetryService _restTelemetryService;
    private readonly IRemoteHostServer _hostServer;

    private string _sessionId;
    private string _pin;
    private PcSystemInfo? _lastCollectedInfo;
    private readonly System.Windows.Forms.Timer _autoSendTimer;

    // Host controls
    private Label _lblSessionId = null!;
    private Label _lblPin = null!;
    private TextBox _txtHostPort = null!;
    private NumericUpDown _numQuality = null!;
    private NumericUpDown _numFps = null!;
    private Button _btnToggleHost = null!;
    private Label _lblHostStatus = null!;
    private ListBox _lstHostLog = null!;

    // Viewer controls
    private TextBox _txtRemoteIp = null!;
    private TextBox _txtRemotePort = null!;
    private TextBox _txtRemoteSessionId = null!;
    private TextBox _txtRemotePin = null!;
    private Button _btnConnectRemote = null!;

    // System Info & REST controls
    private Label _lblSysSummary = null!;
    private TextBox _txtRestUrl = null!;
    private TextBox _txtApiKeyHeader = null!;
    private TextBox _txtApiKeyValue = null!;
    private TextBox _txtBearerToken = null!;
    private NumericUpDown _numAutoInterval = null!;
    private Button _btnCollectInfo = null!;
    private Button _btnSendRest = null!;
    private Label _lblRestStatus = null!;
    private TextBox _txtJsonPreview = null!;

    public MainForm(
        ISystemInfoCollector systemInfoCollector,
        IRestTelemetryService restTelemetryService,
        IRemoteHostServer hostServer)
    {
        _systemInfoCollector = systemInfoCollector;
        _restTelemetryService = restTelemetryService;
        _hostServer = hostServer;

        _sessionId = GenerateSessionId();
        _pin = GeneratePin();

        _autoSendTimer = new System.Windows.Forms.Timer();
        _autoSendTimer.Tick += async (_, _) => await CollectAndSendRestAsync();

        InitializeLayout();
        WireHostEvents();

        Shown += async (_, _) => await CollectSystemInfoAsync();
        FormClosing += async (_, _) =>
        {
            _autoSendTimer.Stop();
            await _hostServer.DisposeAsync();
        };
    }

    private void InitializeLayout()
    {
        Text = "BuhoRemoteDesk — Control Remoto & Telemetría REST";
        Size = new Size(1240, 820);
        MinimumSize = new Size(1060, 720);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(17, 24, 39);
        ForeColor = Color.FromArgb(243, 244, 246);
        Font = new Font("Segoe UI", 9.5f);

        // Header
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 60,
            BackColor = Color.FromArgb(15, 23, 42),
            Padding = new Padding(20, 10, 20, 10)
        };
        var lblTitle = new Label
        {
            Text = "BuhoRemoteDesk",
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            ForeColor = Color.FromArgb(56, 189, 248),
            AutoSize = true,
            Location = new Point(20, 10)
        };
        var lblSubtitle = new Label
        {
            Text = "Control Remoto tipo AnyDesk + Inventario Completo de PC & Capa REST",
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = Color.FromArgb(148, 163, 184),
            AutoSize = true,
            Location = new Point(225, 18)
        };
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);

        // Main Split Layout
        var mainGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(14)
        };
        mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
        mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));

        // Left Column: Host + Viewer
        var leftPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 8, 0)
        };
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 58f));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));

        leftPanel.Controls.Add(BuildHostCard(), 0, 0);
        leftPanel.Controls.Add(BuildViewerCard(), 0, 1);

        // Right Column: PC Info + REST Layer
        var rightCard = BuildSystemInfoAndRestCard();

        mainGrid.Controls.Add(leftPanel, 0, 0);
        mainGrid.Controls.Add(rightCard, 1, 0);

        Controls.Add(mainGrid);
        Controls.Add(header);
    }

    private Panel BuildHostCard()
    {
        var card = CreateCard("1. Este Equipo (Anfitrión / Permitir Control)");
        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 42, 14, 12) };

        var lblIdCaption = new Label { Text = "Tu ID de Sesión:", Location = new Point(14, 44), AutoSize = true, ForeColor = Color.FromArgb(148, 163, 184) };
        _lblSessionId = new Label
        {
            Text = _sessionId,
            Location = new Point(14, 66),
            AutoSize = true,
            Font = new Font("Consolas", 18f, FontStyle.Bold),
            ForeColor = Color.FromArgb(56, 189, 248)
        };
        var btnCopyId = CreateButton("Copiar ID", new Point(220, 68), new Size(85, 28), Color.FromArgb(51, 65, 85));
        btnCopyId.Click += (_, _) => Clipboard.SetText(_sessionId);

        var lblPinCaption = new Label { Text = "PIN de Acceso:", Location = new Point(14, 108), AutoSize = true, ForeColor = Color.FromArgb(148, 163, 184) };
        _lblPin = new Label
        {
            Text = _pin,
            Location = new Point(14, 130),
            AutoSize = true,
            Font = new Font("Consolas", 16f, FontStyle.Bold),
            ForeColor = Color.FromArgb(52, 211, 153)
        };
        var btnRegenPin = CreateButton("Nuevo PIN", new Point(140, 130), new Size(95, 28), Color.FromArgb(51, 65, 85));
        btnRegenPin.Click += (_, _) =>
        {
            _pin = GeneratePin();
            _lblPin.Text = _pin;
            _hostServer.Pin = _pin;
            AppendHostLog($"PIN regenerado: {_pin}");
        };

        var lblPort = new Label { Text = "Puerto TCP:", Location = new Point(14, 174), AutoSize = true };
        _txtHostPort = CreateTextBox("7070", new Point(100, 171), 65);

        var lblQuality = new Label { Text = "Calidad JPEG:", Location = new Point(180, 174), AutoSize = true };
        _numQuality = new NumericUpDown
        {
            Location = new Point(275, 171),
            Width = 55,
            Minimum = 20,
            Maximum = 95,
            Value = 60,
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White
        };

        var lblFps = new Label { Text = "FPS:", Location = new Point(342, 174), AutoSize = true };
        _numFps = new NumericUpDown
        {
            Location = new Point(380, 171),
            Width = 50,
            Minimum = 5,
            Maximum = 30,
            Value = 18,
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White
        };

        _btnToggleHost = CreateButton("Iniciar Servidor Anfitrión", new Point(14, 210), new Size(210, 34), Color.FromArgb(16, 185, 129));
        _btnToggleHost.Click += async (_, _) => await ToggleHostServerAsync();

        _lblHostStatus = new Label
        {
            Text = "Estado: Detenido",
            Location = new Point(236, 218),
            AutoSize = true,
            ForeColor = Color.FromArgb(248, 113, 113)
        };

        _lstHostLog = new ListBox
        {
            Location = new Point(14, 254),
            Size = new Size(440, 110),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(203, 213, 225),
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 8.5f)
        };

        body.Controls.AddRange([
            lblIdCaption, _lblSessionId, btnCopyId,
            lblPinCaption, _lblPin, btnRegenPin,
            lblPort, _txtHostPort, lblQuality, _numQuality, lblFps, _numFps,
            _btnToggleHost, _lblHostStatus, _lstHostLog
        ]);
        card.Controls.Add(body);
        return card;
    }

    private Panel BuildViewerCard()
    {
        var card = CreateCard("2. Controlar Otra PC (Visor Remoto)");
        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 42, 14, 12) };

        var lblIp = new Label { Text = "IP / Host Remoto:", Location = new Point(14, 52), AutoSize = true };
        _txtRemoteIp = CreateTextBox("127.0.0.1", new Point(140, 49), 180);

        var lblRPort = new Label { Text = "Puerto:", Location = new Point(332, 52), AutoSize = true };
        _txtRemotePort = CreateTextBox("7070", new Point(386, 49), 65);

        var lblRId = new Label { Text = "ID Sesión (opc.):", Location = new Point(14, 90), AutoSize = true };
        _txtRemoteSessionId = CreateTextBox(string.Empty, new Point(140, 87), 180);

        var lblRPin = new Label { Text = "PIN:", Location = new Point(332, 90), AutoSize = true };
        _txtRemotePin = CreateTextBox(string.Empty, new Point(372, 87), 79);

        _btnConnectRemote = CreateButton("Conectar y Controlar PC", new Point(14, 134), new Size(230, 36), Color.FromArgb(14, 165, 233));
        _btnConnectRemote.Click += async (_, _) => await ConnectToRemoteAsync();

        var lblHint = new Label
        {
            Text = "Tip: Puedes probar en la misma PC usando 127.0.0.1 y el PIN generado arriba.",
            Location = new Point(14, 182),
            AutoSize = true,
            ForeColor = Color.FromArgb(148, 163, 184),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Italic)
        };

        body.Controls.AddRange([
            lblIp, _txtRemoteIp, lblRPort, _txtRemotePort,
            lblRId, _txtRemoteSessionId, lblRPin, _txtRemotePin,
            _btnConnectRemote, lblHint
        ]);
        card.Controls.Add(body);
        return card;
    }

    private Panel BuildSystemInfoAndRestCard()
    {
        var card = CreateCard("3. Información Completa de la PC & Capa de Servicio REST");
        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 42, 14, 12) };

        _lblSysSummary = new Label
        {
            Text = "Recolectando información de hardware, sistema operativo, discos y red...",
            Location = new Point(14, 46),
            Size = new Size(640, 46),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Color.FromArgb(203, 213, 225)
        };

        var lblRestUrl = new Label { Text = "Endpoint REST (POST):", Location = new Point(14, 102), AutoSize = true };
        _txtRestUrl = CreateTextBox("https://httpbin.org/post", new Point(165, 99), 480);
        _txtRestUrl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        var lblKeyHeader = new Label { Text = "Header API Key:", Location = new Point(14, 136), AutoSize = true };
        _txtApiKeyHeader = CreateTextBox("X-Api-Key", new Point(165, 133), 130);

        var lblKeyVal = new Label { Text = "Valor API Key:", Location = new Point(310, 136), AutoSize = true };
        _txtApiKeyValue = CreateTextBox(string.Empty, new Point(405, 133), 240);
        _txtApiKeyValue.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        var lblBearer = new Label { Text = "Bearer Token (opc.):", Location = new Point(14, 170), AutoSize = true };
        _txtBearerToken = CreateTextBox(string.Empty, new Point(165, 167), 270);

        var lblAuto = new Label { Text = "Auto-envío (seg):", Location = new Point(450, 170), AutoSize = true };
        _numAutoInterval = new NumericUpDown
        {
            Location = new Point(565, 167),
            Width = 80,
            Minimum = 0,
            Maximum = 3600,
            Value = 0,
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White
        };
        _numAutoInterval.ValueChanged += (_, _) => ConfigureAutoSendTimer();

        _btnCollectInfo = CreateButton("Recolectar Info PC", new Point(14, 206), new Size(165, 34), Color.FromArgb(51, 65, 85));
        _btnCollectInfo.Click += async (_, _) => await CollectSystemInfoAsync();

        _btnSendRest = CreateButton("Enviar Info a Servicio REST", new Point(190, 206), new Size(215, 34), Color.FromArgb(99, 102, 241));
        _btnSendRest.Click += async (_, _) => await CollectAndSendRestAsync();

        var btnCopyJson = CreateButton("Copiar JSON", new Point(416, 206), new Size(115, 34), Color.FromArgb(51, 65, 85));
        btnCopyJson.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_txtJsonPreview.Text))
            {
                Clipboard.SetText(_txtJsonPreview.Text);
                _lblRestStatus.Text = "JSON copiado al portapapeles.";
            }
        };

        _lblRestStatus = new Label
        {
            Text = "Listo para recolectar y enviar telemetría REST.",
            Location = new Point(14, 248),
            Size = new Size(640, 22),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Color.FromArgb(56, 189, 248)
        };

        _txtJsonPreview = new TextBox
        {
            Location = new Point(14, 276),
            Size = new Size(640, 400),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(167, 243, 208),
            Font = new Font("Consolas", 9f),
            BorderStyle = BorderStyle.FixedSingle
        };

        body.Controls.AddRange([
            _lblSysSummary,
            lblRestUrl, _txtRestUrl,
            lblKeyHeader, _txtApiKeyHeader, lblKeyVal, _txtApiKeyValue,
            lblBearer, _txtBearerToken, lblAuto, _numAutoInterval,
            _btnCollectInfo, _btnSendRest, btnCopyJson,
            _lblRestStatus, _txtJsonPreview
        ]);
        card.Controls.Add(body);
        return card;
    }

    private void WireHostEvents()
    {
        _hostServer.StatusChanged += (_, msg) => AppendHostLog(msg);
        _hostServer.ClientConnected += (_, client) => AppendHostLog($"[CONECTADO] Visor: {client}");
        _hostServer.ClientDisconnected += (_, client) => AppendHostLog($"[DESCONECTADO] Visor: {client}");
    }

    private async Task ToggleHostServerAsync()
    {
        if (_hostServer.IsRunning)
        {
            await _hostServer.StopAsync();
            _btnToggleHost.Text = "Iniciar Servidor Anfitrión";
            _btnToggleHost.BackColor = Color.FromArgb(16, 185, 129);
            _lblHostStatus.Text = "Estado: Detenido";
            _lblHostStatus.ForeColor = Color.FromArgb(248, 113, 113);
            return;
        }

        if (!int.TryParse(_txtHostPort.Text, out int port) || port < 1 || port > 65535)
        {
            MessageBox.Show(this, "Ingresa un puerto TCP válido (1 - 65535).", "Puerto inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _hostServer.JpegQuality = (int)_numQuality.Value;
        _hostServer.TargetFps = (int)_numFps.Value;
        await _hostServer.StartAsync(port, _sessionId, _pin);

        _btnToggleHost.Text = "Detener Servidor Anfitrión";
        _btnToggleHost.BackColor = Color.FromArgb(239, 68, 68);
        _lblHostStatus.Text = $"Estado: Activo (:{port})";
        _lblHostStatus.ForeColor = Color.FromArgb(52, 211, 153);
    }

    private async Task ConnectToRemoteAsync()
    {
        if (string.IsNullOrWhiteSpace(_txtRemoteIp.Text) ||
            !int.TryParse(_txtRemotePort.Text, out int port))
        {
            MessageBox.Show(this, "Ingresa una IP/Host y puerto válidos.", "Datos incompletos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _btnConnectRemote.Enabled = false;
        _btnConnectRemote.Text = "Conectando...";

        var viewerClient = new TcpRemoteViewerClient();
        try
        {
            var response = await viewerClient.ConnectAsync(
                _txtRemoteIp.Text,
                port,
                new RemoteHandshakeRequest
                {
                    SessionId = _txtRemoteSessionId.Text.Trim(),
                    Pin = _txtRemotePin.Text.Trim(),
                    ViewerMachineName = Environment.MachineName
                });

            if (!response.Accepted)
            {
                await viewerClient.DisposeAsync();
                MessageBox.Show(this, response.Message, "Acceso denegado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var viewerForm = new RemoteViewerForm(
                viewerClient,
                string.IsNullOrWhiteSpace(response.HostMachineName) ? _txtRemoteIp.Text : response.HostMachineName,
                response.ScreenWidth,
                response.ScreenHeight);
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
            _btnConnectRemote.Text = "Conectar y Controlar PC";
        }
    }

    private async Task CollectSystemInfoAsync()
    {
        _btnCollectInfo.Enabled = false;
        try
        {
            _lastCollectedInfo = await _systemInfoCollector.CollectAsync(_sessionId);
            double ramGb = Math.Round(_lastCollectedInfo.Memory.TotalPhysicalBytes / (1024.0 * 1024 * 1024), 2);
            _lblSysSummary.Text =
                $"Equipo: {_lastCollectedInfo.MachineName} ({_lastCollectedInfo.CurrentUser}) | SO: {_lastCollectedInfo.OsName}\r\n" +
                $"CPU: {_lastCollectedInfo.Processor.Name} | RAM: {ramGb} GB ({_lastCollectedInfo.Memory.UsagePercentage}% usada) | Discos: {_lastCollectedInfo.Disks.Count} | Red: {_lastCollectedInfo.NetworkInterfaces.Count}";

            _txtJsonPreview.Text = JsonSerializer.Serialize(_lastCollectedInfo, PrettyJsonOptions);
        }
        catch (Exception ex)
        {
            _lblRestStatus.Text = $"Error recolectando info: {ex.Message}";
            _lblRestStatus.ForeColor = Color.FromArgb(248, 113, 113);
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
            if (_lastCollectedInfo is null)
            {
                await CollectSystemInfoAsync();
            }
            else
            {
                _lastCollectedInfo = await _systemInfoCollector.CollectAsync(_sessionId);
                _txtJsonPreview.Text = JsonSerializer.Serialize(_lastCollectedInfo, PrettyJsonOptions);
            }

            var config = new RestTelemetryConfig
            {
                EndpointUrl = _txtRestUrl.Text.Trim(),
                ApiKeyHeaderName = _txtApiKeyHeader.Text.Trim(),
                ApiKey = _txtApiKeyValue.Text.Trim(),
                BearerToken = _txtBearerToken.Text.Trim(),
                TimeoutSeconds = 15
            };

            _lblRestStatus.Text = "Enviando inventario al servicio REST...";
            _lblRestStatus.ForeColor = Color.FromArgb(56, 189, 248);

            var result = await _restTelemetryService.SendSystemInfoAsync(_lastCollectedInfo!, config);
            if (result.Success)
            {
                _lblRestStatus.Text = $"[OK HTTP {result.StatusCode}] Enviado en {result.DurationMs} ms ({result.SentAtUtc.ToLocalTime():HH:mm:ss})";
                _lblRestStatus.ForeColor = Color.FromArgb(52, 211, 153);
            }
            else
            {
                _lblRestStatus.Text = $"[ERROR] {result.ErrorMessage} ({result.DurationMs} ms)";
                _lblRestStatus.ForeColor = Color.FromArgb(248, 113, 113);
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
        }
    }

    private void AppendHostLog(string message)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            if (IsDisposed) return;
            _lstHostLog.Items.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {message}");
            if (_lstHostLog.Items.Count > 100)
            {
                _lstHostLog.Items.RemoveAt(_lstHostLog.Items.Count - 1);
            }
        });
    }

    private static Panel CreateCard(string title)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(31, 41, 55),
            Margin = new Padding(0, 0, 0, 10)
        };
        var titleBar = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0)
        };
        panel.Controls.Add(titleBar);
        return panel;
    }

    private static TextBox CreateTextBox(string text, Point location, int width) => new()
    {
        Text = text,
        Location = location,
        Width = width,
        BackColor = Color.FromArgb(15, 23, 42),
        ForeColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle
    };

    private static Button CreateButton(string text, Point location, Size size, Color backColor) => new()
    {
        Text = text,
        Location = location,
        Size = size,
        BackColor = backColor,
        ForeColor = Color.White,
        FlatStyle = FlatStyle.Flat,
        Cursor = Cursors.Hand,
        Font = new Font("Segoe UI", 9f, FontStyle.Bold)
    };

    private static string GenerateSessionId()
    {
        int part1 = RandomNumberGenerator.GetInt32(100, 999);
        int part2 = RandomNumberGenerator.GetInt32(100, 999);
        int part3 = RandomNumberGenerator.GetInt32(100, 999);
        return $"{part1} {part2} {part3}";
    }

    private static string GeneratePin()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> pin = stackalloc char[6];
        for (int i = 0; i < pin.Length; i++)
        {
            pin[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
        }
        return new string(pin);
    }
}
