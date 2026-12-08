using System.Drawing;

namespace BuhoRemoteDesk.App.Forms;

/// <summary>
/// Diálogo modal limpio para solicitar el PIN de seguridad antes de cerrar o modificar ajustes protegidos.
/// </summary>
public sealed class PinPromptDialog : Form
{
    private readonly TextBox _txtPin;

    public string EnteredPin => _txtPin.Text.Trim();

    public PinPromptDialog(string actionDescription)
    {
        Text = "Verificación de Seguridad — BuhoRemoteDesk";
        Size = new Size(400, 215);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.White;
        ForeColor = Color.FromArgb(15, 23, 42);
        Font = new Font("Segoe UI", 9.5f);

        var accentBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 4,
            BackColor = Color.FromArgb(234, 88, 12)
        };

        var lblTitle = new Label
        {
            Text = "PIN de Seguridad Requerido",
            Location = new Point(22, 20),
            AutoSize = true,
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };

        var lblDesc = new Label
        {
            Text = actionDescription,
            Location = new Point(22, 48),
            Size = new Size(340, 34),
            ForeColor = Color.FromArgb(71, 85, 105)
        };

        _txtPin = new TextBox
        {
            Location = new Point(22, 90),
            Width = 340,
            UseSystemPasswordChar = true,
            Font = new Font("Segoe UI", 11f),
            BorderStyle = BorderStyle.FixedSingle
        };

        var btnCancel = new Button
        {
            Text = "Cancelar",
            Location = new Point(186, 132),
            Size = new Size(84, 32),
            DialogResult = DialogResult.Cancel,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(241, 245, 249),
            ForeColor = Color.FromArgb(51, 65, 85),
            Cursor = Cursors.Hand
        };
        btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

        var btnConfirm = new Button
        {
            Text = "Autorizar",
            Location = new Point(278, 132),
            Size = new Size(84, 32),
            DialogResult = DialogResult.OK,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(234, 88, 12),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnConfirm.FlatAppearance.BorderSize = 0;

        AcceptButton = btnConfirm;
        CancelButton = btnCancel;

        Controls.AddRange([accentBar, lblTitle, lblDesc, _txtPin, btnCancel, btnConfirm]);
    }
}
