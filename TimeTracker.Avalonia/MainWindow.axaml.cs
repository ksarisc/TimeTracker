using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace TimeTracker;

public record HistoryRow(string Name, string Started, string Ended, string Minutes);

public partial class MainWindow : Window
{
    private readonly Database _db = new();
    private readonly ObservableCollection<HistoryRow> _rows = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    private readonly TextBox _txtTask;
    private readonly Button _btnStop;
    private readonly TextBlock _blkCurrent;
    private readonly DataGrid _history;

    private TaskEntry? _active;
    private int _tick;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _txtTask = this.FindControl<TextBox>("TaskBox")!;
        _btnStop = this.FindControl<Button>("StopButton")!;
        _blkCurrent = this.FindControl<TextBlock>("CurrentText")!;
        _history = this.FindControl<DataGrid>("HistoryGrid")!;
        _history.ItemsSource = _rows;

        _txtTask.KeyDown += TxtTask_KeyDown;
        _btnStop.Click += (_, _) => { _db.StopActive(); Reload(); };

        _timer.Tick += (_, _) =>
        {
            UpdateCurrentText();
            if (++_tick % 10 == 0) RefreshGrid(); // keep the running row's minutes fresh
        };

        Opened += (_, _) =>
        {
            Reload();   // resumes an entry left open (e.g. after a crash)
            _timer.Start();
            _txtTask.Focus();
        };

        // Don't let a closed app keep counting time
        Closing += (_, _) => _db.StopActive();
    }

    private void TxtTask_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;

        var name = (_txtTask.Text ?? "").Trim();
        if (name.Length == 0) return;

        _db.SwitchTo(name); // stops the previous task, starts the new one
        _txtTask.Text = "";
        Reload();
    }

    private void Reload()
    {
        _active = _db.GetActive();
        UpdateCurrentText();
        RefreshGrid();
    }

    private void UpdateCurrentText()
    {
        if (_active is null)
        {
            _blkCurrent.Text = "No task running";
            return;
        }

        var section = _active.Minutes;
        var total = _db.GetTotalMinutes(_active.Name);
        _blkCurrent.Text =
            $"{_active.Name}\n{section:0.0} min this section  |  {total:0.0} min total";
    }

    private void RefreshGrid()
    {
        _rows.Clear();
        foreach (var e in _db.GetRecent())
        {
            _rows.Add(new HistoryRow(
                e.Name,
                e.StartedUtc.ToLocalTime().ToString("g"),
                e.EndedUtc?.ToLocalTime().ToString("g") ?? "(running)",
                e.Minutes.ToString("0.0")));
        }
    }
}
