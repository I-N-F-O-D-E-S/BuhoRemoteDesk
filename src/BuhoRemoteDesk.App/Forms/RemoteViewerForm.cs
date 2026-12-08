using System.Drawing;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.App.Forms;

/// <summary>
/// Ventana de visualización y control remoto de baja latencia con panel lateral de chat en tiempo real.
/// </summary>
public sealed class RemoteViewerForm : Form
{
    private readonly IRemoteViewerClient _viewerClient;
    private readonly IPeerDirectoryService? _directoryService;
    private readonly string _directoryBaseUrl;
    private readonly string _directoryApiKey;
    private readonly string _sessionId;
    private readonly string _localSenderName;
    private readonly string _hostTitle;
    private readonly int _remoteWidth;
    private readonly int _remoteHeight;

    private readonly PictureBox _canvas;
    private readonly ToolStripLabel _lblStats;
    private readonly ToolStripButton _btnToggleInput;
    private readonly ToolStripButton _btnFitScreen;
    private readonly ToolStripButton _btnToggleChat;

    private readonly Panel _chatPanel;
    private readonly ListBox _lstChat;
    private readonly TextBox _txtChatInput;

    // Renderizado sin cola (siempre muestra el último frame para evitar lag)
    private RemoteFrame? _pendingFrame;
    private int _renderScheduled;

    private long _lastMouseMoveTicks;
    private int _frameCount;
    private DateTime _fpsWindowStart = DateTime.UtcNow;
    private int _currentFps;
    private bool _inputEnabled = true;
    private bool _fitToWindow = true;

    public RemoteViewerForm(
        IRemoteViewerClient viewerClient,
        string hostTitle,
        int remoteWidth,
        int remoteHeight,
        string sessionId = "",
        string localSenderName = "Técnico",
        IPeerDirectoryService? directoryService = null,
        string directoryBaseUrl = "",
        string directoryApiKey = "")
    {
        _viewerClient = viewerClient;
        _hostTitle = hostTitle;
        _remoteWidth = Math.Max(1, remoteWidth);
        _remoteHeight = Math.Max(1, remoteHeight);
        _sessionId = sessionId;
        _localSenderName = localSenderName;
        _directoryService = directoryService;
        _directoryBaseUrl = directoryBaseUrl;
        _directoryApiKey = directoryApiKey;

        Text = $"BuhoRemoteDesk — Control Remoto [{_hostTitle}]";
        Size = new Size(1280, 780);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(248, 250, 252);
        KeyPreview = true;

        var toolStrip = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            BackColor = Color.White,
            ForeColor = Color.FromArgb(15, 23, 42),
            Padding = new Padding(8, 4, 8, 4)
        };

        var lblHost = new ToolStripLabel($"Equipo: {_hostTitle} ({_remoteWidth}x{_remoteHeight})")
        {
            ForeColor = Color.FromArgb(234, 88, 12),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };

        _lblStats = new ToolStripLabel("FPS: 0")
        {
            ForeColor = Color.FromArgb(71, 85, 105)
        };

        _btnToggleInput = new ToolStripButton("Control Mouse/Teclado: ON")
        {
            Checked = true,
            CheckOnClick = true,
            ForeColor = Color.FromArgb(15, 23, 42)
        };
        _btnToggleInput.CheckedChanged += (_, _) =>
        {
            _inputEnabled = _btnToggleInput.Checked;
            _btnToggleInput.Text = _inputEnabled ? "Control Mouse/Teclado: ON" : "Control Mouse/Teclado: OFF";
        };

        _btnFitScreen = new ToolStripButton("Ajustar a Ventana")
        {
            Checked = true,
            CheckOnClick = true,
            ForeColor = Color.FromArgb(15, 23, 42)
        };
        _btnFitScreen.CheckedChanged += (_, _) =>
        {
            _fitToWindow = _btnFitScreen.Checked;
            if (_canvas is not null)
            {
                _canvas.SizeMode = _fitToWindow ? PictureBoxSizeMode.Zoom : PictureBoxSizeMode.Normal;
            }
        };

        _btnToggleChat = new ToolStripButton("Chat en Vivo")
        {
            Checked = true,
            CheckOnClick = true,
            ForeColor = Color.FromArgb(234, 88, 12),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };
        _btnToggleChat.CheckedChanged += (_, _) =>
        {
            if (_chatPanel is not null)
            {
                _chatPanel.Visible = _btnToggleChat.Checked;
            }
        };

        var btnDisconnect = new ToolStripButton("Desconectar")
        {
            ForeColor = Color.FromArgb(220, 38, 38),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Alignment = ToolStripItemAlignment.Right
        };
        btnDisconnect.Click += async (_, _) =>
        {
            await _viewerClient.DisconnectAsync();
            Close();
        };

        toolStrip.Items.Add(lblHost);
        toolStrip.Items.Add(new ToolStripSeparator());
        toolStrip.Items.Add(_lblStats);
        toolStrip.Items.Add(new ToolStripSeparator());
        toolStrip.Items.Add(_btnToggleInput);
        toolStrip.Items.Add(_btnFitScreen);
        toolStrip.Items.Add(_btnToggleChat);
        toolStrip.Items.Add(btnDisconnect);

        _canvas = new PictureBox
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Black,
            SizeMode = PictureBoxSizeMode.Zoom,
            TabStop = true
        };

        // Panel lateral de Chat (Blanco & Naranja)
        _chatPanel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 290,
            BackColor = Color.White,
            Padding = new Padding(12)
        };
        _chatPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(226, 232, 240), 1);
            e.Graphics.DrawLine(pen, 0, 0, 0, _chatPanel.Height);
        };

        var lblChatTitle = new Label
        {
            Text = "Chat de Sesión",
            Dock = DockStyle.Top,
            Height = 34,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };

        var chatInputBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            Padding = new Padding(0, 6, 0, 0)
        };

        _txtChatInput = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 9.5f)
        };
        _txtChatInput.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendChatAsync();
            }
        };

        var btnSendChat = new Button
        {
            Text = "Enviar",
            Dock = DockStyle.Right,
            Width = 68,
            BackColor = Color.FromArgb(234, 88, 12),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnSendChat.FlatAppearance.BorderSize = 0;
        btnSendChat.Click += async (_, _) => await SendChatAsync();

        chatInputBar.Controls.Add(_txtChatInput);
        chatInputBar.Controls.Add(btnSendChat);

        _lstChat = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(248, 250, 252),
            ForeColor = Color.FromArgb(15, 23, 42),
            Font = new Font("Segoe UI", 9f)
        };

        _chatPanel.Controls.Add(_lstChat);
        _chatPanel.Controls.Add(chatInputBar);
        _chatPanel.Controls.Add(lblChatTitle);

        Controls.Add(_canvas);
        Controls.Add(_chatPanel);
        Controls.Add(toolStrip);

        WireEvents();
    }

    private void WireEvents()
    {
        _viewerClient.FrameReceived += OnFrameReceived;
        _viewerClient.ChatMessageReceived += OnChatMessageReceived;
        _viewerClient.Disconnected += OnDisconnected;

        _canvas.MouseMove += async (_, e) => await HandleMouseAsync(RemoteInputType.MouseMove, e);
        _canvas.MouseDown += async (_, e) =>
        {
            _canvas.Focus();
            await HandleMouseAsync(RemoteInputType.MouseDown, e);
        };
        _canvas.MouseUp += async (_, e) => await HandleMouseAsync(RemoteInputType.MouseUp, e);
        _canvas.MouseWheel += async (_, e) => await HandleMouseWheelAsync(e);

        KeyDown += async (_, e) =>
        {
            if (_txtChatInput.Focused) return;
            await HandleKeyAsync(RemoteInputType.KeyDown, e);
        };
        KeyUp += async (_, e) =>
        {
            if (_txtChatInput.Focused) return;
            await HandleKeyAsync(RemoteInputType.KeyUp, e);
        };

        FormClosing += async (_, _) =>
        {
            _viewerClient.FrameReceived -= OnFrameReceived;
            _viewerClient.ChatMessageReceived -= OnChatMessageReceived;
            _viewerClient.Disconnected -= OnDisconnected;
            await _viewerClient.DisposeAsync();
        };
    }

    private void OnFrameReceived(object? sender, RemoteFrame frame)
    {
        if (IsDisposed || !IsHandleCreated) return;

        // Reemplaza cualquier frame pendiente no pintado: cero acumulación de lag
        Interlocked.Exchange(ref _pendingFrame, frame);
        if (Interlocked.CompareExchange(ref _renderScheduled, 1, 0) == 0)
        {
            BeginInvoke(RenderLatestFrame);
        }
    }

    private void RenderLatestFrame()
    {
        try
        {
            if (IsDisposed) return;

            var frame = Interlocked.Exchange(ref _pendingFrame, null);
            if (frame is not null)
            {
                using var ms = new MemoryStream(frame.JpegBytes);
                var img = Image.FromStream(ms);

                var oldImage = _canvas.Image;
                _canvas.Image = img;
                oldImage?.Dispose();

                _frameCount++;
                var elapsed = (DateTime.UtcNow - _fpsWindowStart).TotalSeconds;
                if (elapsed >= 1.0)
                {
                    _currentFps = (int)Math.Round(_frameCount / elapsed);
                    _frameCount = 0;
                    _fpsWindowStart = DateTime.UtcNow;
                    _lblStats.Text = $"FPS: {_currentFps} | {frame.Width}x{frame.Height}";
                }
            }
        }
        catch
        {
            // Ignorar frames corruptos puntuales
        }
        finally
        {
            Interlocked.Exchange(ref _renderScheduled, 0);
            if (_pendingFrame is not null && !IsDisposed && IsHandleCreated)
            {
                if (Interlocked.CompareExchange(ref _renderScheduled, 1, 0) == 0)
                {
                    BeginInvoke(RenderLatestFrame);
                }
            }
        }
    }

    private void OnChatMessageReceived(object? sender, ChatMessageDto msg)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            if (IsDisposed) return;
            _lstChat.Items.Add($"[{msg.SentAtUtc.ToLocalTime():HH:mm}] {msg.SenderName}: {msg.Message}");
            _lstChat.TopIndex = Math.Max(0, _lstChat.Items.Count - 1);
        });
    }

    private async Task SendChatAsync()
    {
        string text = _txtChatInput.Text.Trim();
        if (string.IsNullOrEmpty(text) || !_viewerClient.IsConnected) return;

        _txtChatInput.Clear();
        _lstChat.Items.Add($"[{DateTime.Now:HH:mm}] Yo: {text}");
        _lstChat.TopIndex = Math.Max(0, _lstChat.Items.Count - 1);

        await _viewerClient.SendChatMessageAsync(_sessionId, _localSenderName, text);

        if (_directoryService is not null && !string.IsNullOrWhiteSpace(_directoryBaseUrl))
        {
            try
            {
                await _directoryService.PersistChatMessageAsync(
                    _directoryBaseUrl,
                    _directoryApiKey,
                    new ChatMessageDto
                    {
                        SessionId = _sessionId,
                        SenderName = _localSenderName,
                        Message = text,
                        SentAtUtc = DateTimeOffset.UtcNow
                    });
            }
            catch
            {
                // No bloquear chat en vivo si falla persistencia REST
            }
        }
    }

    private void OnDisconnected(object? sender, string reason)
    {
        if (IsDisposed || !IsHandleCreated) return;

        BeginInvoke(() =>
        {
            if (IsDisposed) return;
            MessageBox.Show(this, reason, "Sesión Finalizada", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        });
    }

    private async Task HandleMouseAsync(RemoteInputType type, MouseEventArgs e)
    {
        if (!_inputEnabled || !_viewerClient.IsConnected) return;

        if (type == RemoteInputType.MouseMove)
        {
            long now = Environment.TickCount64;
            if (now - _lastMouseMoveTicks < 16) return;
            _lastMouseMoveTicks = now;
        }

        if (!TryMapToNormalized(e.X, e.Y, out double normX, out double normY)) return;

        await _viewerClient.SendInputAsync(new RemoteInputEvent
        {
            InputType = type,
            NormalizedX = normX,
            NormalizedY = normY,
            MouseButton = MapMouseButton(e.Button)
        });
    }

    private async Task HandleMouseWheelAsync(MouseEventArgs e)
    {
        if (!_inputEnabled || !_viewerClient.IsConnected) return;
        if (!TryMapToNormalized(e.X, e.Y, out double normX, out double normY)) return;

        await _viewerClient.SendInputAsync(new RemoteInputEvent
        {
            InputType = RemoteInputType.MouseWheel,
            NormalizedX = normX,
            NormalizedY = normY,
            WheelDelta = e.Delta
        });
    }

    private async Task HandleKeyAsync(RemoteInputType type, KeyEventArgs e)
    {
        if (!_inputEnabled || !_viewerClient.IsConnected) return;

        e.Handled = true;
        e.SuppressKeyPress = true;

        await _viewerClient.SendInputAsync(new RemoteInputEvent
        {
            InputType = type,
            VirtualKeyCode = (ushort)e.KeyCode
        });
    }

    private bool TryMapToNormalized(int controlX, int controlY, out double normX, out double normY)
    {
        normX = 0;
        normY = 0;

        int imgW = _canvas.Image?.Width ?? _remoteWidth;
        int imgH = _canvas.Image?.Height ?? _remoteHeight;
        if (imgW <= 0 || imgH <= 0 || _canvas.ClientSize.Width <= 0 || _canvas.ClientSize.Height <= 0)
        {
            return false;
        }

        if (!_fitToWindow)
        {
            normX = Math.Clamp((double)controlX / imgW, 0, 1);
            normY = Math.Clamp((double)controlY / imgH, 0, 1);
            return true;
        }

        float ratioX = (float)_canvas.ClientSize.Width / imgW;
        float ratioY = (float)_canvas.ClientSize.Height / imgH;
        float scale = Math.Min(ratioX, ratioY);

        float drawW = imgW * scale;
        float drawH = imgH * scale;
        float offsetX = (_canvas.ClientSize.Width - drawW) / 2f;
        float offsetY = (_canvas.ClientSize.Height - drawH) / 2f;

        normX = Math.Clamp((controlX - offsetX) / drawW, 0, 1);
        normY = Math.Clamp((controlY - offsetY) / drawH, 0, 1);
        return true;
    }

    private static RemoteMouseButton MapMouseButton(MouseButtons button) => button switch
    {
        MouseButtons.Left => RemoteMouseButton.Left,
        MouseButtons.Right => RemoteMouseButton.Right,
        MouseButtons.Middle => RemoteMouseButton.Middle,
        _ => RemoteMouseButton.None
    };
}
