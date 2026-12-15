using System.Reflection;
using UBM.Core.Engine;
using UBM.Core.Logging;

namespace UBM.Core.Extras;

public interface IPlugin { string Name { get; } IEnumerable<IMacroModule> CreateModules(); }

/// <summary>Charge des plugins (.dll) depuis un dossier ; une DLL défaillante est ignorée et journalisée. Les plugins ont les mêmes droits que l'application : n'installer que des plugins de confiance.</summary>
public static class PluginLoader
{
    public static IReadOnlyList<IPlugin> FromAssembly(Assembly a)
    {
        var l = new List<IPlugin>();
        foreach (var t in a.GetTypes().Where(t => typeof(IPlugin).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null))
            l.Add((IPlugin)Activator.CreateInstance(t)!);
        return l;
    }
    public static IReadOnlyList<IPlugin> FromDirectory(string dir, Logger log)
    {
        var all = new List<IPlugin>(); if (!Directory.Exists(dir)) return all;
        foreach (var dll in Directory.GetFiles(dir, "*.dll"))
        {
            try { all.AddRange(FromAssembly(Assembly.LoadFrom(dll))); log.Info("Plugins", "Chargé : " + Path.GetFileName(dll)); }
            catch (Exception e) { log.Error("Plugins", $"{Path.GetFileName(dll)} ignoré : {e.Message}"); }
        }
        return all;
    }
}
