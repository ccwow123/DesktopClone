namespace DesktopClone;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(ReadAutoRunArgument(args), HasSwitch(args, "--tray")));
    }

    /// <summary>
    /// 解析 --run "程序或脚本路径":启动分身并在登录完成后自动到分身里运行。
    /// 未提供时返回 null,行为与手动启动完全一致。
    /// </summary>
    private static string? ReadAutoRunArgument(string[] args)
    {
        for (var index = 0; index < args.Length - 1; index++)
        {
            if (args[index].Equals("--run", StringComparison.OrdinalIgnoreCase))
            {
                return args[index + 1];
            }
        }

        return null;
    }

    /// <summary>是否存在开关参数(如 --tray)。</summary>
    private static bool HasSwitch(string[] args, string name)
    {
        foreach (var argument in args)
        {
            if (argument.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
