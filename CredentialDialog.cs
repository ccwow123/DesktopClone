using System.Security;
using DesktopClone.Services;

namespace DesktopClone;

/// <summary>
/// 设置桌面分身自动登录凭据的小对话框。
/// 密码交给 Windows 凭据管理器保存，不写入 settings.json。
/// </summary>
internal sealed class CredentialDialog : Form
{
    private readonly TextBox _accountBox = new()
    {
        Dock = DockStyle.Fill,
        Margin = new Padding(0, 4, 0, 4)
    };

    private readonly TextBox _passwordBox = new()
    {
        Dock = DockStyle.Fill,
        UseSystemPasswordChar = true,
        Margin = new Padding(0, 4, 0, 4)
    };

    private readonly Label _statusLabel = new()
    {
        AutoSize = true,
        MaximumSize = new Size(380, 0),
        ForeColor = SystemColors.GrayText,
        Margin = new Padding(0, 8, 0, 0)
    };

    private readonly Button _deleteButton = new()
    {
        Text = "删除已保存的密码",
        AutoSize = true,
        MinimumSize = new Size(130, 30),
        Margin = new Padding(0, 0, 8, 0)
    };

    public CredentialDialog()
    {
        Text = "自动登录凭据";
        Font = new Font("Microsoft YaHei UI", 9f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;

        var savedAccount = DesktopTwinCredential.GetSavedAccount();
        _accountBox.Text = savedAccount ?? Environment.UserName;
        UpdateStatus(savedAccount);

        var layout = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 5,
            Padding = new Padding(14, 14, 14, 10),
            Dock = DockStyle.Fill
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
        for (var row = 0; row < 5; row++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        layout.Controls.Add(CreateFieldLabel("Windows 账户"), 0, 0);
        layout.Controls.Add(_accountBox, 1, 0);
        layout.Controls.Add(CreateFieldLabel("账户密码"), 0, 1);
        layout.Controls.Add(_passwordBox, 1, 1);

        var note = new Label
        {
            Text = "分身登录只认账户密码，不能用 PIN / 指纹 / 人脸。\n"
                   + "本地账户写 .\\用户名 或 计算机名\\用户名；微软账户写完整邮箱。\n"
                   + "密码只保存在 Windows 凭据管理器，不会写进配置文件。\n"
                   + "保存后，每次启动分身会自动登录，不用再手输密码。",
            AutoSize = true,
            MaximumSize = new Size(380, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 8, 0, 0)
        };
        layout.Controls.Add(note, 0, 2);
        layout.SetColumnSpan(note, 2);
        layout.Controls.Add(_statusLabel, 0, 3);
        layout.SetColumnSpan(_statusLabel, 2);

        var saveButton = new Button
        {
            Text = "保存",
            AutoSize = true,
            MinimumSize = new Size(90, 30),
            Margin = new Padding(8, 0, 0, 0)
        };
        saveButton.Click += OnSaveClicked;

        var closeButton = new Button
        {
            Text = "关闭",
            DialogResult = DialogResult.Cancel,
            AutoSize = true,
            MinimumSize = new Size(90, 30),
            Margin = new Padding(8, 0, 0, 0)
        };

        _deleteButton.Click += OnDeleteClicked;

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 10, 0, 0)
        };
        buttons.Controls.Add(closeButton);
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(_deleteButton);
        layout.Controls.Add(buttons, 0, 4);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        CancelButton = closeButton;
    }

    private void OnSaveClicked(object? sender, EventArgs e)
    {
        var account = _accountBox.Text.Trim();
        var password = _passwordBox.Text;
        if (string.IsNullOrWhiteSpace(account) || string.IsNullOrEmpty(password))
        {
            MessageBox.Show(this, "请填写 Windows 账户和密码。", "自动登录凭据",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            DesktopTwinCredential.Save(account, password);
            _passwordBox.Clear();
            UpdateStatus(account);
            MessageBox.Show(this, "密码已保存到 Windows 凭据管理器。\n下次启动分身会自动登录。",
                "自动登录凭据", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            MessageBox.Show(this, exception.Message, "保存失败",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnDeleteClicked(object? sender, EventArgs e)
    {
        try
        {
            DesktopTwinCredential.Delete();
            _passwordBox.Clear();
            UpdateStatus(null);
            MessageBox.Show(this, "已删除保存的密码，下次启动分身需要手动输入。",
                "自动登录凭据", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (InvalidOperationException exception)
        {
            MessageBox.Show(this, exception.Message, "删除失败",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void UpdateStatus(string? savedAccount)
    {
        _statusLabel.Text = string.IsNullOrEmpty(savedAccount)
            ? "当前状态：未保存密码，每次启动分身需手动输入。"
            : $"当前状态：已保存「{savedAccount}」的密码，启动分身将自动登录。";
        _deleteButton.Enabled = !string.IsNullOrEmpty(savedAccount);
    }

    private static Label CreateFieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 8, 12, 8)
    };
}
