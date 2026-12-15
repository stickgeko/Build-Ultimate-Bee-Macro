using System.Text.Json;

namespace UBM.Core.Config;

/// <summary>Profils illimités stockés en JSON (un fichier par profil) : création, duplication, suppression, import/export, sauvegarde atomique.</summary>
public sealed class ProfileManager
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _dir;
    public ProfileManager(string directory) { _dir = directory; Directory.CreateDirectory(_dir); }

    private static string Safe(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Nom de profil vide.");
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Trim();
    }
    private string PathOf(string name) => Path.Combine(_dir, Safe(name) + ".json");

    public IReadOnlyList<string> List() => Directory.GetFiles(_dir, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).OrderBy(x => x).ToList();
    public bool Exists(string name) => File.Exists(PathOf(name));

    public Profile Create(string name)
    {
        if (Exists(name)) throw new InvalidOperationException($"Le profil '{name}' existe déjà.");
        var p = new Profile { Name = Safe(name) };
        Save(p); return p;
    }

    public Profile Load(string name)
    {
        var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(PathOf(name))) ?? throw new InvalidDataException("Profil illisible.");
        return p;
    }

    /// <summary>Écriture atomique (fichier temporaire puis remplacement) : pas de profil corrompu en cas de coupure.</summary>
    public void Save(Profile p)
    {
        var path = PathOf(p.Name); var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(p, Json));
        File.Move(tmp, path, overwrite: true);
    }

    public Profile Duplicate(string source, string newName)
    {
        if (Exists(newName)) throw new InvalidOperationException($"Le profil '{newName}' existe déjà.");
        var p = Load(source); p.Name = Safe(newName); Save(p); return p;
    }

    public void Delete(string name) { if (Exists(name)) File.Delete(PathOf(name)); }

    public void Export(string name, string destFile) => File.Copy(PathOf(name), destFile, overwrite: true);

    public Profile Import(string srcFile, bool overwrite = false)
    {
        var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(srcFile)) ?? throw new InvalidDataException("Fichier de profil invalide.");
        p.Name = Safe(p.Name);
        if (Exists(p.Name) && !overwrite) { var i = 2; while (Exists($"{p.Name}_{i}")) i++; p.Name = $"{p.Name}_{i}"; }
        Save(p); return p;
    }
}
