using FolderVault.Crypto;

namespace FolderVault.UI;

/// <summary>Runs one operation on a background thread and shows its progress.</summary>
internal sealed class ProgressForm : Form
{
    private readonly Func<IProgress<OperationProgress>, CancellationToken, string> _work;
    private readonly CancellationTokenSource _cts = new();
    private readonly ProgressBar _bar = new() { Width = 400, Minimum = 0, Maximum = 1000, Style = ProgressBarStyle.Continuous };
    private readonly Label _status = new() { AutoSize = true, Text = "Starting…", MaximumSize = new Size(400, 0) };
    private readonly Button _cancel = new() { Text = "Cancel", AutoSize = true, MinimumSize = new Size(90, 0) };
    private bool _done;

    public string? Result { get; private set; }
    public Exception? Error { get; private set; }

    public ProgressForm(string title, Func<IProgress<OperationProgress>, CancellationToken, string> work)
    {
        _work = work;
        Text = title;
        Font = SystemFonts.MessageBoxFont ?? Font;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(14);
        Icon = AppIcon.Get();

        var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
        layout.Controls.Add(_status);
        _bar.Margin = new Padding(0, 8, 0, 0);
        layout.Controls.Add(_bar);
        _cancel.Anchor = AnchorStyles.Right;
        _cancel.Margin = new Padding(0, 12, 0, 0);
        _cancel.Click += (_, _) => RequestCancel();
        layout.Controls.Add(_cancel);
        Controls.Add(layout);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();

        var progress = new Progress<OperationProgress>(p =>
        {
            // Reports are posted asynchronously and can arrive after the form has closed.
            if (IsDisposed || Disposing) return;
            _bar.Value = (int)Math.Clamp(p.Fraction * 1000, 0, 1000);
            if (!_cts.IsCancellationRequested) _status.Text = p.Status;
        });

        try
        {
            Result = await Task.Run(() => _work(progress, _cts.Token));
        }
        catch (Exception ex)
        {
            Error = ex;
        }

        _done = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_done)
        {
            e.Cancel = true;
            RequestCancel();
        }
        base.OnFormClosing(e);
    }

    private void RequestCancel()
    {
        if (_cts.IsCancellationRequested) return;
        _cts.Cancel();
        _cancel.Enabled = false;
        _status.Text = "Cancelling…";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cts.Dispose();
        base.Dispose(disposing);
    }
}
