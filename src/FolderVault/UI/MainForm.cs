using FolderVault.Crypto;
using FolderVault.Shell;

namespace FolderVault.UI;

internal sealed class MainForm : Form
{
    private readonly CheckBox _menuToggle = new() { Text = "Show \"Encrypt with FolderVault\" when I right-click a folder", AutoSize = true };
    private bool _updatingToggle;

    public MainForm()
    {
        Text = "FolderVault";
        Font = SystemFonts.MessageBoxFont ?? Font;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(18);
        AllowDrop = true;
        Icon = AppIcon.Get();

        var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };

        layout.Controls.Add(new Label
        {
            Text = "FolderVault",
            AutoSize = true,
            Font = new Font(Font.FontFamily, Font.Size * 1.6f, FontStyle.Bold),
        });
        layout.Controls.Add(new Label
        {
            Text = "Lock a folder with a password (AES-256). Drop a folder or a .fvault file on this window, or use the buttons.",
            AutoSize = true,
            MaximumSize = new Size(440, 0),
            Margin = new Padding(0, 4, 0, 14),
        });

        var encrypt = BigButton("Encrypt a folder…");
        encrypt.Click += (_, _) => PickFolder();
        var decrypt = BigButton("Decrypt a .fvault file…");
        decrypt.Click += (_, _) => PickFile();

        var row = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        row.Controls.Add(encrypt);
        row.Controls.Add(decrypt);
        layout.Controls.Add(row);

        if (PackageInfo.IsPackaged)
        {
            // Store / MSIX install: the package adds the right-click entries itself.
            layout.Controls.Add(new Label
            {
                Text = "Right-click a folder and choose \"Encrypt with FolderVault\", or double-click a .fvault file to decrypt it.",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                MaximumSize = new Size(440, 0),
                Margin = new Padding(0, 16, 0, 0),
            });
        }
        else
        {
            _menuToggle.Margin = new Padding(0, 16, 0, 0);
            _menuToggle.CheckedChanged += (_, _) => ToggleMenu();
            layout.Controls.Add(_menuToggle);
            layout.Controls.Add(new Label
            {
                Text = "On Windows 11 it's under \"Show more options\" (or hold Shift while right-clicking).",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                MaximumSize = new Size(440, 0),
                Margin = new Padding(18, 0, 0, 0),
            });

            _updatingToggle = true;
            _menuToggle.Checked = ShellIntegration.IsRegistered();
            _updatingToggle = false;
        }

        Controls.Add(layout);

        DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
        };
        DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths)
                BeginInvoke(() => Open(paths[0])); // let Explorer finish the drag first
        };
    }

    private void Open(string path)
    {
        if (Directory.Exists(path)) Flows.Encrypt(path, this);
        else if (path.EndsWith(VaultFormat.Extension, StringComparison.OrdinalIgnoreCase)) Flows.Decrypt(path, this);
        else MessageBox.Show(this, "Drop a folder to encrypt it, or a .fvault file to decrypt it.", "FolderVault");
    }

    private void PickFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = "Choose a folder to encrypt", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) == DialogResult.OK) Flows.Encrypt(dialog.SelectedPath, this);
    }

    private void PickFile()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Choose an encrypted folder",
            Filter = "FolderVault files (*.fvault)|*.fvault",
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) Flows.Decrypt(dialog.FileName, this);
    }

    private void ToggleMenu()
    {
        if (_updatingToggle) return;
        try
        {
            if (_menuToggle.Checked) ShellIntegration.Register();
            else ShellIntegration.Unregister();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Couldn't change the right-click menu.\n\n{ex.Message}", "FolderVault", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _updatingToggle = true;
            _menuToggle.Checked = ShellIntegration.IsRegistered();
            _updatingToggle = false;
        }
    }

    private static Button BigButton(string text) => new()
    {
        Text = text,
        AutoSize = true,
        MinimumSize = new Size(200, 44),
        Margin = new Padding(0, 0, 12, 0),
    };
}
