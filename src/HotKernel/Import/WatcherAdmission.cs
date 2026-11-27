using System.Reflection;
using System.Security.Cryptography;
using MegaCrit.Sts2.Core.Models;

namespace CombatSolver.HotKernel;

/// <summary>
/// 建根检查里观者内容的放行判定。Watcher fork 专用。
///
/// 两个条件都满足才放行：
/// 1. 模型所在程序集就是核对过的那一份观者（按文件 SHA256 钉住，不按版本号——作者可能不升版本就改签名）；
/// 2. 模型 ID 在 <see cref="HotWatcher.ImplementedEntries"/> 里。
///
/// 任何一条不满足，就和其他第三方内容一样拒绝整场，不按原版语义去猜。
/// </summary>
internal static class WatcherAdmission
{
    public const string WatcherAssemblyName = "Watcher";

    /// <summary>观者 0.10.20（创意工坊 3747526116，2026-11-20 那一版）。</summary>
    public const string VerifiedWatcherDllSha256 =
        "0d7a99072c1c70d518d27e4ec7b74fa12f30a532229d728f227eb18758855029";

    private static readonly object Gate = new();
    private static Assembly? _checkedAssembly;
    private static bool _checkedResult;

    public static bool IsAdmitted(AbstractModel model)
    {
        Type type = model.GetType();
        if (!string.Equals(type.Assembly.GetName().Name, WatcherAssemblyName, StringComparison.Ordinal))
            return false;
        if (!IsVerifiedAssembly(type.Assembly))
            return false;
        return HotWatcher.ImplementedEntries.Contains(model.Id.Entry);
    }

    /// <summary>把拒绝原因说清楚：是版本没核对过，还是这一样还没实现。</summary>
    public static string DescribeRejection(AbstractModel model)
    {
        Type type = model.GetType();
        if (!IsVerifiedAssembly(type.Assembly))
        {
            return $"观者 mod 的版本没有核对过（需要 0.10.20，SHA256 {VerifiedWatcherDllSha256[..12]}…），"
                + $"{type.Name} 暂不支持";
        }
        return $"观者内容 {model.Id.Entry}（{type.Name}）还没有实现";
    }

    private static bool IsVerifiedAssembly(Assembly assembly)
    {
        lock (Gate)
        {
            if (ReferenceEquals(_checkedAssembly, assembly))
                return _checkedResult;
            _checkedAssembly = assembly;
            _checkedResult = string.Equals(TryComputeSha256(assembly), VerifiedWatcherDllSha256, StringComparison.Ordinal);
            return _checkedResult;
        }
    }

    private static string? TryComputeSha256(Assembly assembly)
    {
        string location = assembly.Location;
        if (string.IsNullOrEmpty(location) || !File.Exists(location))
            return null;
        using FileStream stream = File.OpenRead(location);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
