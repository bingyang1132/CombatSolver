namespace CombatSolver;

/// <summary>
/// 观者适配临时版（Watcher fork）和上游作者之间的边界。
///
/// 上游的在线状态、跑局统计和问题包上传都发到原作者的服务器。原作者不支持第三方内容，
/// fork 的数据（尤其是观者战斗的问题包）不该进他的统计和收件箱，所以 fork 里一律不发：
/// 在线状态节点不启动（更新提示也就不会把玩家引回上游版），跑局统计只在本地记，
/// 「上传问题包」改成导出到桌面，再请玩家到 自动观者仓库的 GitHub issue 反馈。
/// </summary>
internal static class WatcherForkPolicy
{
    internal static bool UpstreamReportingDisabled => true;

    internal const string IssueUrl = "https://github.com/bingyang1132/AutoWatcher/issues";
}
