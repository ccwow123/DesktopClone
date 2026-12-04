namespace DesktopClone.Services;

/// <summary>本工具启动过的程序(「程序管理」面板里的一条记录)。</summary>
internal sealed class ProgramRecord
{
    /// <summary>程序或脚本的完整路径。</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>最后一次启动时间;通过「添加程序…」加入、从未启动过时为 null。</summary>
    public DateTime? LastLaunchedAt { get; set; }
}
