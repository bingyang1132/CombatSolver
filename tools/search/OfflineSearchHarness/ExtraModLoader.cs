using System.Reflection;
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

            int before = modelTypes.Count;
            modelTypes.AddRange(types.Where(t => !t.IsAbstract && !t.IsInterface && t.IsSubclassOf(typeof(AbstractModel))));
            trace($"extra_mod_models {assembly.GetName().Name} {modelTypes.Count - before}");
        }
        return modelTypes.ToArray();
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
