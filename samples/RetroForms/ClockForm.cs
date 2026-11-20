using System.Diagnostics;

namespace RetroForms;

internal sealed class ClockForm : SampleForm
{
    private System.Threading.Timer? _timer;
    private readonly Label _time;
    private readonly Label _date;
    private readonly Label _elapsed;
    private readonly Stopwatch _stopwatch = new();
    private readonly CheckBox _utc;

    public ClockForm() : base("Clock", 480, 280)
    {
        _time = AddLabel("", 24, 24, 432, 32);
        _date = AddLabel("", 24, 72, 432);
        _utc = new CheckBox { Text = "&UTC", Location = new Point(24, 108), Size = new Size(120, 28) };
        Controls.Add(_utc);
        _elapsed = AddLabel("", 24, 156, 432);
        AddButton("&Start / Stop", 24, 204, 192, () => { if (_stopwatch.IsRunning) _stopwatch.Stop(); else _stopwatch.Start(); UpdateClock(); });
        AddButton("&Reset", 232, 204, 192, () => { _stopwatch.Reset(); UpdateClock(); });
        _utc.CheckedChanged += (_, _) => UpdateClock();
        // SynchronizationContext works with both the WinForms and TextForms message loops.
        // Timers never access controls from their worker thread.
        Load += (_, _) =>
        {
            var context = SynchronizationContext.Current ?? throw new InvalidOperationException("UI context missing.");
            _timer = new System.Threading.Timer(_ =>
                context.Post(_ => { if (!IsDisposed && !Disposing) UpdateClock(); }, null), null, 0, 1000);
        };
        UpdateClock();
        var clock = new ToolStripMenuItem("&Uhr");
        var utc = Command("&UTC", () => _utc.Checked = !_utc.Checked);
        _utc.CheckedChanged += (_, _) => utc.Checked = _utc.Checked;
        clock.DropDownItems.AddRange([
            utc,
            new ToolStripSeparator(),
            Command("&Start / Stop", () => { if (_stopwatch.IsRunning) _stopwatch.Stop(); else _stopwatch.Start(); UpdateClock(); }, Keys.F5),
            Command("&Zuruecksetzen", () => { _stopwatch.Reset(); UpdateClock(); }, Keys.F6),
        ]);
        AddMenuBar(true, FileMenu(), clock);
    }

    private void UpdateClock()
    {
        DateTime now = _utc.Checked ? DateTime.UtcNow : DateTime.Now;
        _time.Text = now.ToString("HH:mm:ss") + (_utc.Checked ? " UTC" : " Lokalzeit");
        _date.Text = now.ToString("D");
        _elapsed.Text = $"Stoppuhr: {_stopwatch.Elapsed:hh\\:mm\\:ss} {(_stopwatch.IsRunning ? "(laeuft)" : "(gestoppt)")}";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer?.Dispose();
        base.Dispose(disposing);
    }
}
