using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace DesktopClone.Services;

/// <summary>一批程序的运行状态查询结果。</summary>
internal sealed class ProgramRunningSnapshot
{
    /// <summary>查询本身是否成功;为 false 时所有条目都只能显示为「未知」。</summary>
    public bool Available { get; set; }

    private Dictionary<string, bool> Running { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsRunning(string path) => Running.TryGetValue(path, out var running) && running;

    public void Set(string path, bool running) => Running[path] = running;
}

/// <summary>
/// 「程序管理」用到的计划任务:每个程序/脚本对应一个固定名字的隐藏任务,
/// 用任务是否处于运行状态判断程序是否还在分身里运行(脚本同样适用)。
/// </summary>
internal static class ProgramTasks
{
    private const string TaskPrefix = "DesktopClone-Run-";
    private const int TaskStateQueued = 2;
    private const int TaskStateRunning = 4;

    /// <summary>按程序路径生成稳定的任务名(路径不区分大小写)。</summary>
    public static string BuildName(string executablePath)
    {
        var normalized = Path.GetFullPath(executablePath).ToLowerInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return TaskPrefix + Convert.ToHexString(hash.AsSpan(0, 8));
    }

    /// <summary>查询一批程序是否正在运行;整体查询失败时 Available 为 false。</summary>
    public static ProgramRunningSnapshot QueryRunning(IReadOnlyCollection<string> paths)
    {
        var snapshot = new ProgramRunningSnapshot();
        if (paths.Count == 0)
        {
            snapshot.Available = true;
            return snapshot;
        }

        object? schedulerObject = null;
        object? rootFolderObject = null;
        try
        {
            var schedulerType = Type.GetTypeFromProgID("Schedule.Service");
            if (schedulerType is null)
            {
                return snapshot;
            }

            schedulerObject = Activator.CreateInstance(schedulerType);
            if (schedulerObject is null)
            {
                return snapshot;
            }

            dynamic scheduler = schedulerObject;
            scheduler.Connect();
            rootFolderObject = scheduler.GetFolder("\\");
            dynamic rootFolder = rootFolderObject;

            foreach (var path in paths)
            {
                try
                {
                    dynamic task = rootFolder.GetTask(BuildName(path));
                    var state = (int)task.State;
                    snapshot.Set(path, state is TaskStateRunning or TaskStateQueued);
                }
                catch (Exception exception) when (exception is COMException or FileNotFoundException
                                                      or TargetInvocationException
                                                      or UnauthorizedAccessException)
                {
                    // 任务不存在(从未启动/已被清理)或无权访问,视为未运行。
                    snapshot.Set(path, false);
                }
            }

            snapshot.Available = true;
        }
        catch (Exception exception) when (exception is COMException or InvalidCastException
                                              or TargetInvocationException or DllNotFoundException
                                              or UnauthorizedAccessException)
        {
            // 连不上任务计划程序:整体状态未知。
        }
        finally
        {
            Release(rootFolderObject);
            Release(schedulerObject);
        }

        return snapshot;
    }

    /// <summary>删除程序对应的隐藏任务;任务不存在或正在运行时静默失败。</summary>
    public static void TryDelete(string executablePath)
    {
        object? schedulerObject = null;
        object? rootFolderObject = null;
        try
        {
            var schedulerType = Type.GetTypeFromProgID("Schedule.Service");
            if (schedulerType is null)
            {
                return;
            }

            schedulerObject = Activator.CreateInstance(schedulerType);
            if (schedulerObject is null)
            {
                return;
            }

            dynamic scheduler = schedulerObject;
            scheduler.Connect();
            rootFolderObject = scheduler.GetFolder("\\");
            dynamic rootFolder = rootFolderObject;
            rootFolder.DeleteTask(BuildName(executablePath), 0);
        }
        catch (Exception exception) when (exception is COMException or FileNotFoundException
                                              or InvalidCastException or TargetInvocationException
                                              or UnauthorizedAccessException)
        {
            // 任务不存在或正在运行:忽略。
        }
        finally
        {
            Release(rootFolderObject);
            Release(schedulerObject);
        }
    }

    private static void Release(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.FinalReleaseComObject(comObject);
        }
    }
}
