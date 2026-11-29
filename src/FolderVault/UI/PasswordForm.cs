namespace FolderVault.UI;

internal sealed class PasswordForm : Form
{
    public const int MinPasswordLength = 8;

    private readonly bool _encrypt;
    private readonly TextBox _password = new() { UseSystemPasswordChar = true, Width = 340 };
    private readonly TextBox _confirm = new() { UseSystemPasswordChar = true, Width = 340 };
    private readonly CheckBox _show = new() { Text = "Show password", AutoSize = true };
    private readonly CheckBox _deleteSource = new() { AutoSize = true };
    private readonly Label _error = new() { AutoSize = true, ForeColor = Color.Firebrick, MaximumSize = new Size(340, 0) };

    public string Password => _password.Text;
    public bool DeleteSource => _deleteSource.Checked;

    public PasswordForm(bool encrypt, string targetName, string? initialError = null)
    {
        _encrypt = encrypt;
        Text = encrypt ? "Encrypt folder — FolderVault" : "Decrypt — FolderVault";
        Font = SystemFonts.MessageBoxFont ?? Font;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(14);
        Icon = AppIcon.Get();

        var layout = new TableLayoutPanel
        {
            ColumnCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
        };

        layout.Controls.Add(new Label
        {
            Text = (encrypt ? "Folder:  " : "File:  ") + targetName,
            AutoSize = true,
            MaximumSize = new Size(340, 0),
            Font = new Font(Font, FontStyle.Bold),
        });

        layout.Controls.Add(Caption(encrypt ? "Choose a password" : "Password"));
        layout.Controls.Add(_password);

        if (encrypt)
        {
            layout.Controls.Add(Caption("Type it again"));
            layout.Controls.Add(_confirm);
        }

        _show.Margin = new Padding(0, 6, 0, 0);
        _show.CheckedChanged += (_, _) =>
        {
            _password.UseSystemPasswordChar = !_show.Checked;
            _confirm.UseSystemPasswordChar = !_show.Checked;
        };
        layout.Controls.Add(_show);

        _deleteSource.Text = encrypt
            ? "Delete the original folder after encrypting (recommended)"
            : "Delete the encrypted file after decrypting";
        _deleteSource.Checked = encrypt;
        _deleteSource.Margin = new Padding(0, 10, 0, 0);
        layout.Controls.Add(_deleteSource);

        if (encrypt)
        {
            layout.Controls.Add(new Label
            {
                Text = "There is no password recovery. If you forget this password, the files can't be opened by anyone — including you.",
                AutoSize = true,
                MaximumSize = new Size(340, 0),
                ForeColor = Color.DarkGoldenrod,
                Margin = new Padding(0, 10, 0, 0),
            });
        }

        _error.Margin = new Padding(0, 8, 0, 0);
        _error.Text = initialError ?? "";
        layout.Controls.Add(_error);

        var ok = new Button { Text = encrypt ? "Encrypt" : "Decrypt", AutoSize = true, MinimumSize = new Size(90, 0) };
        var cancel = new Button { Text = "Cancel", AutoSize = true, MinimumSize = new Size(90, 0), DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) => TryAccept();

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 0, 0),
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        layout.Controls.Add(buttons);

        Controls.Add(layout);
        AcceptButton = ok;
        CancelButton = cancel;

        // Launched from Explorer's menu, the window can open behind it; bring it forward.
        Shown += (_, _) =>
        {
            Activate();
            _password.Focus();
        };
    }

    private void TryAccept()
    {
        if (_encrypt)
        {
            if (_password.Text.Length < MinPasswordLength)
            {
                ShowError($"Use at least {MinPasswordLength} characters. A short sentence works well.");
                return;
            }
            if (_password.Text != _confirm.Text)
            {
                ShowError("The two passwords don't match.");
                return;
            }
        }
        else if (_password.Text.Length == 0)
        {
            ShowError("Enter the password.");
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _password.Focus();
        _password.SelectAll();
    }

    private static Label Caption(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Margin = new Padding(0, 10, 0, 2),
    };
}
