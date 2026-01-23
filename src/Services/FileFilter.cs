namespace HardlinkAnalyzer;

/// <summary>
/// Filtre pour exclure certains types de fichiers basé sur les extensions
/// </summary>
public class FileFilter
{
    private readonly HashSet<string> _excludedExtensions;

    public FileFilter(IEnumerable<string>? excludedExtensions = null)
    {
        _excludedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        if (excludedExtensions != null)
        {
            foreach (var ext in excludedExtensions)
            {
                AddExclusion(ext);
            }
        }
    }

    /// <summary>
    /// Ajoute une extension à exclure (avec ou sans le point)
    /// </summary>
    public void AddExclusion(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
            return;

        // Normaliser l'extension (s'assurer qu'elle commence par un point)
        var normalizedExt = extension.StartsWith(".") ? extension : "." + extension;
        _excludedExtensions.Add(normalizedExt);
    }

    /// <summary>
    /// Supprime une extension de la liste d'exclusion
    /// </summary>
    public void RemoveExclusion(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
            return;

        var normalizedExt = extension.StartsWith(".") ? extension : "." + extension;
        _excludedExtensions.Remove(normalizedExt);
    }

    /// <summary>
    /// Vérifie si un fichier doit être accepté (non exclu)
    /// </summary>
    public bool ShouldIncludeFile(string filePath)
    {
        if (_excludedExtensions.Count == 0)
            return true;

        var extension = Path.GetExtension(filePath);
        return !_excludedExtensions.Contains(extension);
    }

    /// <summary>
    /// Filtre une liste de fichiers en excluant ceux avec des extensions blacklistées
    /// </summary>
    public IEnumerable<string> FilterFiles(IEnumerable<string> files)
    {
        return files.Where(ShouldIncludeFile);
    }

    /// <summary>
    /// Obtient la liste des extensions exclues
    /// </summary>
    public IReadOnlyCollection<string> ExcludedExtensions => _excludedExtensions;

    /// <summary>
    /// Obtient le nombre d'extensions exclues
    /// </summary>
    public int ExclusionCount => _excludedExtensions.Count;

    /// <summary>
    /// Parse une chaîne d'extensions séparées par des virgules
    /// </summary>
    public static FileFilter FromString(string? extensionsString)
    {
        if (string.IsNullOrWhiteSpace(extensionsString))
            return new FileFilter();

        var extensions = extensionsString.Split(',', StringSplitOptions.RemoveEmptyEntries)
                                       .Select(ext => ext.Trim())
                                       .Where(ext => !string.IsNullOrWhiteSpace(ext));

        return new FileFilter(extensions);
    }

    /// <summary>
    /// Affiche les informations de filtrage
    /// </summary>
    public void PrintFilterInfo()
    {
        if (_excludedExtensions.Count == 0)
        {
            Console.WriteLine("📄 Aucune extension de fichier exclue");
            return;
        }

        Console.WriteLine($"🚫 Extensions de fichiers exclues ({_excludedExtensions.Count}) :");
        var sortedExtensions = _excludedExtensions.OrderBy(ext => ext).ToList();
        
        // Afficher les extensions par groupes de 8 pour un formatage propre
        for (int i = 0; i < sortedExtensions.Count; i += 8)
        {
            var group = sortedExtensions.Skip(i).Take(8);
            Console.WriteLine($"   • {string.Join(", ", group)}");
        }
    }

    /// <summary>
    /// Crée un filtre avec des exclusions communes pour les développeurs
    /// </summary>
    public static FileFilter CreateDeveloperFilter()
    {
        var extensions = new[]
        {
            // Fichiers temporaires et système
            ".tmp", ".temp", ".bak", ".swp", ".lock", ".pid",
            
            // Outils de développement
            ".log", ".cache", ".suo", ".user", ".vs", ".vscode",
            
            // Build et dépendances
            ".obj", ".pdb", ".ilk", ".tlog", ".idb", ".exe", ".dll",
            
            // Contrôle de version
            ".git", ".gitignore", ".gitkeep",
            
            // IDE et éditeurs
            ".idea", ".vs", ".vscode", ".sublime-workspace"
        };

        return new FileFilter(extensions);
    }

    /// <summary>
    /// Crée un filtre avec des exclusions communes pour les médias
    /// </summary>
    public static FileFilter CreateMediaFilter()
    {
        var extensions = new[]
        {
            // Fichiers de métadonnées
            ".thumbs.db", ".ds_store",
            
            // Fichiers temporaires de traitement
            ".tmp", ".temp", ".processing",
            
            // Fichiers de cache
            ".cache", ".thumbnail"
        };

        return new FileFilter(extensions);
    }
}
