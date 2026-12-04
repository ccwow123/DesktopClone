using System.Runtime.InteropServices;
using DesktopClone.Services;

namespace DesktopClone;

/// <summary>
/// 程序管理面板:列出本工具在分身中启动过的程序/脚本,显示是否仍在运行,
/// 支持再次启动、导出一键启动快捷方式、从历史移除。
/// </summary>
internal sealed class ProgramManagerForm : Form
{
    private const int MaxRecentExited = 5;

    private static readonly Color RunningColor = Color.FromArgb(15, 107, 15);
    private static readonly Color UnknownColor = Color.FromArgb(138, 109, 0);

    private readonly ChildSessionManager _manager;
    private readonly AppSettings _settings;
    private readonly Func<string, IWin32Window?, Task<bool>> _launchAsync;

    private readonly TableLayoutPanel _topPanel = new();
    private readonly DataGridView _grid = new();
    private readonly Label _sessionLabel = new();
    private readonly ToolStripStatusLabel _statusLabel = new()
    {
        Spring = true,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private readonly DataGridViewButtonColumn _operationColumn = new();
    private readonly ContextMenuStrip _rowMenu = new();
    private readonly ToolStripMenuItem _launchItem = new("在分身中启动");
    private readonly ToolStripMenuItem _exportItem = new("导出一键启动快捷方式");
    private readonly ToolStripMenuItem _removeItem = new("从列表移除");

    private ProgramRecord? _menuRecord;
    private ProgramRunningSnapshot? _snapshot;
    private bool _refreshing;

    public ProgramManagerForm(
        ChildSessionManager manager,
        AppSettings settings,
        Func<string, IWin32Window?, Task<bool>> launchAsync)
    {
        _manager = manager;
        _settings = settings;
        _launchAsync = launchAsync;

        Text = "程序管理";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(840, 460);
        MinimumSize = new Size(680, 320);
        Font = new Font("Microsoft YaHei UI", 9f);
        ShowInTaskbar = false;
        MinimizeBox = false;

        BuildTopPanel();
        BuildGrid();
        BuildRowMenu();

        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(_statusLabel);

        Controls.Add(_grid);
        Controls.Add(_topPanel);
        Controls.Add(statusStrip);

        _statusLabel.Text = "正在读取程序列表…";
        Shown += async (_, _) => await RefreshAsync();
    }

    private void BuildTopPanel()
    {
        _topPanel.Dock = DockStyle.Top;
        _topPanel.Height = 42;
        _topPanel.ColumnCount = 2;
        _topPanel.RowCount = 1;
        _topPanel.Padding = new Padding(10, 7, 10, 7);
        _topPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _topPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var addButton = new Button
        {
            Text = "添加程序…",
            AutoSize = true,
            Margin = new Padding(0, 0, 6, 0)
        };
        addButton.Click += OnAddProgramClicked;

        var refreshButton = new Button
        {
            Text = "刷新",
            AutoSize = true,
            Margin = new Padding(0)
        };
        refreshButton.Click += async (_, _) => await RefreshAsync();

        buttons.Controls.Add(addButton);
        buttons.Controls.Add(refreshButton);

        _sessionLabel.AutoSize = false;
        _sessionLabel.Dock = DockStyle.Fill;
        _sessionLabel.TextAlign = ContentAlignment.MiddleRight;
        _sessionLabel.ForeColor = SystemColors.GrayText;

        _topPanel.Controls.Add(buttons, 0, 0);
        _topPanel.Controls.Add(_sessionLabel, 1, 0);
    }

    private void BuildGrid()
    {
        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.AllowUserToOrderColumns = false;
        _grid.RowHeadersVisible = false;
        _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        _grid.BackgroundColor = SystemColors.Window;
        _grid.BorderStyle = BorderStyle.FixedSingle;
        _grid.EditMode = DataGridViewEditMode.EditProgrammatically;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.RowTemplate.Height = 26;

        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "名称",
            Width = 150,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "路径",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "状态",
            Width = 76,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "最后启动",
            Width = 104,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });

        _operationColumn.HeaderText = "操作";
        _operationColumn.Width = 52;
        _operationColumn.FlatStyle = FlatStyle.System;
        _operationColumn.Text = "…";
        _operationColumn.UseColumnTextForButtonValue = true;
        _operationColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
        _grid.Columns.Add(_operationColumn);

        _grid.CellContentClick += OnCellContentClick;
        _grid.CellToolTipTextNeeded += OnCellToolTipTextNeeded;
    }

    private void BuildRowMenu()
    {
        _rowMenu.Items.Add(_launchItem);
        _rowMenu.Items.Add(_exportItem);
        _rowMenu.Items.Add(new ToolStripSeparator());
        _rowMenu.Items.Add(_removeItem);

        _launchItem.Click += async (_, _) => await LaunchSelectedAsync();
        _exportItem.Click += (_, _) => ExportSelected();
        _removeItem.Click += async (_, _) => await RemoveSelectedAsync();
    }

    private async Task RefreshAsync()
    {
        if (_refreshing || IsDisposed)
        {
            return;
        }

        _refreshing = true;
        try
        {
            var records = _settings.ProgramHistory.ToList();
            var paths = records.Select(item => item.Path).ToList();
            var snapshot = paths.Count == 0
                ? new ProgramRunningSnapshot { Available = true }
                : await Task.Run(() => ProgramTasks.QueryRunning(paths));
            if (IsDisposed)
            {
                return;
            }

            _snapshot = snapshot;
            RebuildRows(records, snapshot);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void RebuildRows(List<ProgramRecord> records, ProgramRunningSnapshot snapshot)
    {
        _grid.Rows.Clear();

        var running = records
            .Where(item => snapshot.IsRunning(item.Path))
            .OrderByDescending(item => item.LastLaunchedAt ?? DateTime.MinValue)
            .ToList();
        var exited = records
            .Where(item => !snapshot.IsRunning(item.Path) && item.LastLaunchedAt is not null)
            .OrderByDescending(item => item.LastLaunchedAt)
            .Take(MaxRecentExited)
            .ToList();
        var neverLaunched = records
            .Where(item => !snapshot.IsRunning(item.Path) && item.LastLaunchedAt is null)
            .OrderBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var record in running)
        {
            AddRow(record, "运行中", RunningColor);
        }

        foreach (var record in exited)
        {
            AddRow(record, snapshot.Available ? "已退出" : "未知",
                snapshot.Available ? SystemColors.GrayText : UnknownColor);
        }

        foreach (var record in neverLaunched)
        {
            AddRow(record, "未启动", SystemColors.GrayText);
        }

        var sessionText = _manager.ChildSessionId is { } sessionId
            ? $"分身会话 #{sessionId} · 运行中 {running.Count} 个"
            : "分身未启动";
        _sessionLabel.Text = sessionText;

        if (records.Count == 0)
        {
            _statusLabel.Text = "还没有记录:点「添加程序…」,或先用工具栏「启动程序…」运行一次。";
        }
        else if (!snapshot.Available)
        {
            _statusLabel.Text = "无法查询任务状态,运行状态显示为「未知」。";
        }
        else
        {
            _statusLabel.Text = $"共 {records.Count} 条记录,显示 {running.Count + exited.Count + neverLaunched.Count} 条"
                                + $"(运行中 + 最近 {MaxRecentExited} 个已退出)。";
        }
    }

    private void AddRow(ProgramRecord record, string status, Color statusColor)
    {
        var exists = File.Exists(record.Path);
        var lastStarted = record.LastLaunchedAt?.ToString("MM-dd HH:mm") ?? "—";
        var index = _grid.Rows.Add(
            Path.GetFileName(record.Path),
            record.Path,
            status,
            lastStarted,
            "…");

        var row = _grid.Rows[index];
        row.Tag = record;
        if (!exists)
        {
            row.DefaultCellStyle.ForeColor = SystemColors.GrayText;
        }

        row.Cells[2].Style.ForeColor = statusColor;
    }

    private void OnCellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != _operationColumn.Index)
        {
            return;
        }

        if (_grid.Rows[e.RowIndex].Tag is not ProgramRecord record)
        {
            return;
        }

        _grid.ClearSelection();
        _grid.Rows[e.RowIndex].Selected = true;
        _menuRecord = record;

        var exists = File.Exists(record.Path);
        var hasSession = _manager.ChildSessionId is not null;
        _launchItem.Enabled = exists && hasSession;
        _exportItem.Enabled = exists;
        _removeItem.Enabled = true;

        var cell = _grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
        _rowMenu.Show(_grid, new Point(cell.Left, cell.Bottom));
    }

    private void OnCellToolTipTextNeeded(object? sender, DataGridViewCellToolTipTextNeededEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count)
        {
            return;
        }

        if (_grid.Rows[e.RowIndex].Tag is not ProgramRecord record)
        {
            return;
        }

        e.ToolTipText = File.Exists(record.Path)
            ? record.Path
            : $"{record.Path}\n文件已不存在,启动与导出不可用。";
    }

    private async Task LaunchSelectedAsync()
    {
        if (_menuRecord is not { } record)
        {
            return;
        }

        if (_snapshot?.IsRunning(record.Path) == true)
        {
            var choice = MessageBox.Show(
                this,
                $"{Path.GetFileName(record.Path)} 已在分身中运行,仍要再启动一个吗?",
                "程序管理",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);
            if (choice != DialogResult.Yes)
            {
                return;
            }
        }

        if (await _launchAsync(record.Path, this))
        {
            await RefreshAsync();
        }
    }

    private void ExportSelected()
    {
        if (_menuRecord is not { } record)
        {
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "导出一键启动快捷方式",
            Filter = "快捷方式 (*.lnk)|*.lnk",
            DefaultExt = "lnk",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = Path.GetFileNameWithoutExtension(record.Path) + ".lnk",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            CreateShortcut(dialog.FileName, record.Path);
            _statusLabel.Text = $"已创建:{dialog.FileName}";
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                $"导出失败:{exception.Message}",
                "导出一键启动快捷方式",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private async Task RemoveSelectedAsync()
    {
        if (_menuRecord is not { } record)
        {
            return;
        }

        var running = _snapshot?.IsRunning(record.Path) == true;
        _settings.RemoveProgram(record.Path);
        _settings.Save();

        // 运行中的任务先保留,删除任务会让它看起来像被停掉;只删记录。
        if (!running)
        {
            ProgramTasks.TryDelete(record.Path);
        }

        await RefreshAsync();
    }

    private async void OnAddProgramClicked(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "选择要添加到程序管理的程序或脚本",
            Filter = "可启动 (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd"
                     + "|程序 (*.exe)|*.exe"
                     + "|脚本 (*.bat;*.cmd)|*.bat;*.cmd",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var fullPath = Path.GetFullPath(dialog.FileName);
        _settings.EnsureProgram(fullPath);
        _settings.Save();
        await RefreshAsync();
        SelectPath(fullPath);
    }

    private void SelectPath(string fullPath)
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is ProgramRecord record
                && string.Equals(record.Path, fullPath, StringComparison.OrdinalIgnoreCase))
            {
                _grid.ClearSelection();
                row.Selected = true;
                _grid.CurrentCell = row.Cells[0];
                return;
            }
        }
    }

    /// <summary>生成指向 DesktopClone.exe 的一键启动快捷方式(参数 --run "路径" --tray)。</summary>
    private static void CreateShortcut(string shortcutPath, string targetPath)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("系统未提供 WScript.Shell COM 服务。");
        var executable = Environment.ProcessPath
            ?? throw new InvalidOperationException("无法确定 DesktopClone.exe 的路径。");

        object? shellObject = null;
        object? shortcutObject = null;
        try
        {
            shellObject = Activator.CreateInstance(shellType)
                ?? throw new InvalidOperationException("无法创建 WScript.Shell COM 对象。");
            dynamic shell = shellObject;
            shortcutObject = shell.CreateShortcut(shortcutPath);
            dynamic shortcut = shortcutObject;
            shortcut.TargetPath = executable;
            shortcut.Arguments = $"--run \"{targetPath}\" --tray";
            shortcut.WorkingDirectory = Path.GetDirectoryName(executable) ?? string.Empty;
            shortcut.IconLocation = executable + ",0";
            shortcut.Description = $"一键启动 {Path.GetFileName(targetPath)} 到桌面分身";
            shortcut.Save();
        }
        finally
        {
            foreach (var comObject in new object?[] { shortcutObject, shellObject })
            {
                if (comObject is not null && Marshal.IsComObject(comObject))
                {
                    Marshal.FinalReleaseComObject(comObject);
                }
            }
        }
    }
}
