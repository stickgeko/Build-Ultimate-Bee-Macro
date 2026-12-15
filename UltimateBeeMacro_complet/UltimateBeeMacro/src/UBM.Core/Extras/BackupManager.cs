using System.IO.Compression;

namespace UBM.Core.Extras;

/// <summary>Sauvegarde/restauration (zip horodaté) des profils, calibration et statistiques. Garde les N dernières sauvegardes.</summary>
public sealed class BackupManager
{
    private readonly string _dataDir, _backupDir;
    public int Keep { get; set; } = 20;
    public BackupManager(string dataDir, string backupDir) { _dataDir = dataDir; _backupDir = backupDir; Directory.CreateDirectory(_backupDir); }

    public string Create(string? label = null)
    {
        var name = $"backup_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}{(label == null ? "" : "_" + label)}.zip"; var path = Path.Combine(_backupDir, name);
        ZipFile.CreateFromDirectory(_dataDir, path, CompressionLevel.Optimal, false);
        foreach (var old in List().Skip(Keep)) File.Delete(old);
        return path;
    }
    public IReadOnlyList<string> List() => Directory.GetFiles(_backupDir, "backup_*.zip").OrderByDescending(f => f, StringComparer.Ordinal).ToList();

    /// <summary>Restaure une sauvegarde ; l'état actuel est d'abord sauvegardé (label pre-restore) pour pouvoir revenir en arrière.</summary>
    public void Restore(string zipPath)
    {
        Create("pre-restore");
        var tmp = _dataDir + ".restore_tmp"; if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        ZipFile.ExtractToDirectory(zipPath, tmp);                     // d'abord extraire : un zip corrompu ne détruit rien
        foreach (var f in Directory.GetFiles(_dataDir, "*", SearchOption.AllDirectories)) File.Delete(f);
        foreach (var f in Directory.GetFiles(tmp, "*", SearchOption.AllDirectories))
        { var dest = Path.Combine(_dataDir, Path.GetRelativePath(tmp, f)); Directory.CreateDirectory(Path.GetDirectoryName(dest)!); File.Move(f, dest, true); }
        Directory.Delete(tmp, true);
    }
}
