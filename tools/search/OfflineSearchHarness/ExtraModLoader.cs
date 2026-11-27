using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Modding;

namespace OfflineSearchHarness;

/// <summary>
/// 可选：把第三方内容 mod（目前只为观者）加载进离线宿主，让差分模糊能拿 mod 自己的原生实现
/// 对照内核。环境变量 <c>OFFLINE_HARNESS_EXTRA_MODS</c> 是分号分隔的 DLL 路径；不设就什么都不做，
/// 原版行为与上游完全一致。
///
/// 顺序照游戏：先调 mod 的 <see cref="ModInitializerAttribute"/> 入口（装 Harmony 补丁），
/// 再由调用方把这里返回的模型类型和原版一起交给 <c>ModelDb.Init</c>。
/// </summary>
internal static class ExtraModLoader
{
    public const string EnvVar = "OFFLINE_HARNESS_EXTRA_MODS";

    public static IReadOnlyList<Assembly> Loaded => _loaded;
    private static readonly List<Assembly> _loaded = [];

    public static Type[] LoadAndInitialize(Action<string> trace)
    {
        string? spec = Environment.GetEnvironmentVariable(EnvVar);
        if (string.IsNullOrWhiteSpace(spec))
            return [];

        List<Type> modelTypes = [];
        foreach (string raw in spec.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string path = Path.GetFullPath(raw);
            if (!File.Exists(path))
                throw new FileNotFoundException($"{EnvVar} 里的 mod 程序集不存在。", path);

            Assembly assembly = Assembly.LoadFrom(path);
            _loaded.Add(assembly);
            Type[] types = GetLoadableTypes(assembly);

            foreach (Type initializer in types.Where(t => t.GetCustomAttribute<ModInitializerAttribute>() != null))
            {
                string methodName = initializer.GetCustomAttribute<ModInitializerAttribute>()!.initializerMethod;
                MethodInfo method = initializer.GetMethod(methodName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    ?? throw new MissingMethodException(initializer.FullName, methodName);
                method.Invoke(null, null);
                trace($"extra_mod_init {assembly.GetName().Name} {initializer.FullName}.{methodName}");
            }

            NeutralizePresentation(assembly, types, trace);

            int before = modelTypes.Count;
            modelTypes.AddRange(types.Where(t => !t.IsAbstract && !t.IsInterface && t.IsSubclassOf(typeof(AbstractModel))));
            trace($"extra_mod_models {assembly.GetName().Name} {modelTypes.Count - before}");
        }
        return modelTypes.ToArray();
    }

    /// <summary>
    /// 观者的特效 / 音效 / 骨骼动画帮助类会直接调 Godot 原生函数（例如 GD.RandRange），离线宿主里没有 Godot 引擎，
    /// 一调就是 0xC0000005 崩溃。这里只在离线宿主里把这几个类里返回 void / Task / 引用类型（节点、贴图）的方法换成空操作（引用类型返回 null）。
    /// 它们只做表现，不碰战斗状态（逐个核对过，见 .local/watcher-inventory-0.10.20.md 2.12 / 6.2）。
    /// </summary>
    private static readonly string[] PresentationTypeNames =
    [
        "WatcherMod.WatcherAttackVfxHelper",
        "WatcherMod.WatcherCardVfx",
        "WatcherMod.StanceVfxHelper",
        "WatcherMod.WatcherAudioHelper",
        "WatcherMod.WatcherSkeletonHelper",
        "WatcherMod.WatcherCinematicHelper",
    ];

    private static void NeutralizePresentation(Assembly assembly, Type[] types, Action<string> trace)
    {
        Harmony harmony = new("offline-harness.extra-mod-presentation." + assembly.GetName().Name);
        MethodInfo skipVoid = typeof(ExtraModLoader).GetMethod(nameof(SkipVoid), BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo skipTask = typeof(ExtraModLoader).GetMethod(nameof(SkipTask), BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo skipRef = typeof(ExtraModLoader).GetMethod(nameof(SkipRef), BindingFlags.Static | BindingFlags.NonPublic)!;
        int patched = 0;
        foreach (Type t in types)
        {
            if (!PresentationTypeNames.Contains(t.FullName))
                continue;
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (m.IsAbstract || m.ContainsGenericParameters || m.GetMethodBody() == null)
                    continue;
                MethodInfo? prefix = m.ReturnType == typeof(void) ? skipVoid
                    : m.ReturnType == typeof(Task) ? skipTask
                    : !m.ReturnType.IsValueType && !typeof(Task).IsAssignableFrom(m.ReturnType) ? skipRef
                    : null;
                if (prefix == null)
                    continue;
                harmony.Patch(m, prefix: new HarmonyMethod(prefix));
                patched++;
            }
        }
        trace($"extra_mod_presentation_neutralized {assembly.GetName().Name} {patched}");
    }

    private static bool SkipVoid() => false;

    private static bool SkipRef(ref object? __result)
    {
        __result = null;
        return false;
    }

    private static bool SkipTask(ref Task __result)
    {
        __result = Task.CompletedTask;
        return false;
    }

    private static Type[] GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t != null).ToArray()!;
        }
    }
}
