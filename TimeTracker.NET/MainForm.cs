namespace TaskTimer;

public class MainForm : Form
{
    private readonly Database _db = new();
    private readonly TextBox _txtTask = new();
    private readonly Button _btnStop = new();
    private readonly Label _lblCurrent = new();
    private readonly DataGridView _grid = new();
    private readonly System.Windows.Forms.Timer _tmr = new() { Interval = 1000 };

    private TaskEntry? _active;
    private int _tick;

    public MainForm()
    {
        Text = "Task Timer";
        Width = 640;
        Height = 480;
        MinimumSize = new Size(480, 320);
        StartPosition = FormStartPosition.CenterScreen;

        // Input row
        var pnlInput = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(10, 10, 10, 4) };
        var prompt = new Label { Text = "Task:", AutoSize = true, Left = 10, Top = 15 };
        _txtTask.SetBounds(55, 11, 440, 24);
        _txtTask.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _txtTask.PlaceholderText = "What are you working on? Press Enter to start";
        _txtTask.KeyDown += TaskBox_KeyDown;

        _btnStop.Text = "Stop";
        _btnStop.SetBounds(505, 10, 110, 26);
        _btnStop.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnStop.Click += BtnStop_Click;
        _btnStop.Visible = true;

        pnlInput.Controls.AddRange([prompt, _txtTask, _btnStop]);

        // Current task display
        _lblCurrent.Dock = DockStyle.Top;
        _lblCurrent.Height = 70;
        _lblCurrent.Font = new Font(Font.FontFamily, 14f, FontStyle.Bold);
        _lblCurrent.TextAlign = ContentAlignment.MiddleCenter;

        // History grid
        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.BackgroundColor = SystemColors.Window;
        _grid.Columns.Add("task", "Task");
        _grid.Columns.Add("started", "Started");
        _grid.Columns.Add("ended", "Ended");
        _grid.Columns.Add("minutes", "Minutes");
        _grid.Columns["task"]!.FillWeight = 160;
        _grid.Columns["minutes"]!.FillWeight = 50;

        // Dock order: last added is docked first
        Controls.Add(_grid);
        Controls.Add(_lblCurrent);
        Controls.Add(pnlInput);

        _tmr.Tick += (_, _) =>
        {
            UpdateCurrentLabel();
            if (++_tick % 10 == 0) RefreshGrid(); // keep the running row's minutes fresh
        };

        Load += MainForm_Load;

        // Don't let a closed app keep counting time
        FormClosing += (_, _) => _db.StopActive();
    }

    private void BtnStop_Click(object? sender, EventArgs e)
    {
        _db.StopActive();
        Reload();
    }

    private void MainForm_Load(object? sender, EventArgs e)
    {
        Reload();   // resumes an entry left open (e.g. after a crash)
        _tmr.Start();

        _btnStop.BringToFront();
        _txtTask.Focus();
    }

    private void TaskBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true; // no "ding"

        var name = _txtTask.Text.Trim();
        if (name.Length == 0) return;

        _db.SwitchTo(name); // stops the previous task, starts the new one
        _txtTask.Clear();
        Reload();
    }

    private void Reload()
    {
        _active = _db.GetActive();
        UpdateCurrentLabel();
        RefreshGrid();
    }

    private void UpdateCurrentLabel()
    {
        if (_active is null)
        {
            _lblCurrent.Text = "No task running";
            return;
        }

        var section = _active.Minutes;
        var total = _db.GetTotalMinutes(_active.Name);
        _lblCurrent.Text = $"{_active.Name}\n{section:0.0} min this section  |  {total:0.0} min total";
    }

    private void RefreshGrid()
    {
        var first = _grid.FirstDisplayedScrollingRowIndex;
        _grid.Rows.Clear();
        foreach (var e in _db.GetRecent())
        {
            _grid.Rows.Add(
                e.Name,
                e.StartedUtc.ToLocalTime().ToString("g"),
                e.EndedUtc?.ToLocalTime().ToString("g") ?? "(running)",
                e.Minutes.ToString("0.0"));
        }
        if (first > 0 && first < _grid.Rows.Count)
            _grid.FirstDisplayedScrollingRowIndex = first;
    }
}
