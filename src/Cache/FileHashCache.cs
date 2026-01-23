using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HardlinkAnalyzer;

/// <summary>
/// Entrée de cache pour un fichier avec optimisations
/// </summary>
public record FileCacheEntry
{
    [JsonPropertyName("path")]
    public required string Path { get; init; }
    
    [JsonPropertyName("size")]
    public required long Size { get; init; }
    
    [JsonPropertyName("lastModified")]
    public required DateTime LastModified { get; init; }
    
    [JsonPropertyName("hash")]
    public required string Hash { get; init; }
    
    [JsonPropertyName("inode")]
    public long? Inode { get; init; }
    
    /// <summary>
    /// Hash partiel des premiers et derniers MB du fichier (pour pré-filtrage rapide)
    /// </summary>
    [JsonPropertyName("quickHash")]
    public string? QuickHash { get; init; }
    
    /// <summary>
    /// Taille du bloc utilisé pour le hash rapide
    /// </summary>
    [JsonPropertyName("quickHashSize")]
    public int? QuickHashSize { get; init; }
}

/// <summary>
/// Cache des hashes de fichiers persistant sur disque
/// </summary>
public class FileHashCache
{
    private const string CacheFileName = ".hardlink_cache.json";
    private readonly Dictionary<string, FileCacheEntry> _cache = new();
    private readonly string _cacheFilePath;

    public FileHashCache(string directory)
    {
        _cacheFilePath = Path.Combine(directory, CacheFileName);
        LoadCache();
    }

    /// <summary>
    /// Obtient le hash d'un fichier depuis le cache ou le calcule si nécessaire
    /// </summary>
    public async Task<string> GetHashAsync(string filePath)
    {
        try
        {
            var fileInfo = new FileInfo(filePath);
            
            // Vérifier si le fichier existe dans le cache et s'il est à jour
            if (_cache.TryGetValue(filePath, out var cachedEntry))
            {
                if (cachedEntry.Size == fileInfo.Length && 
                    cachedEntry.LastModified == fileInfo.LastWriteTimeUtc)
                {
                    // Le fichier n'a pas changé, utiliser le hash du cache
                    return cachedEntry.Hash;
                }
            }

            // Calculer le nouveau hash
            var hash = await FileHelper.ComputeSha256Async(filePath);
            
            // Mettre à jour le cache
            var newEntry = new FileCacheEntry
            {
                Path = filePath,
                Size = fileInfo.Length,
                LastModified = fileInfo.LastWriteTimeUtc,
                Hash = hash,
                Inode = GetInodeSafely(filePath)
            };
            
            _cache[filePath] = newEntry;
            return hash;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️  Erreur lors du calcul/cache du hash de {filePath} : {ex.Message}");
            throw;
        }
    }

    /// <summary>
    /// Obtient l'inode de manière sécurisée
    /// </summary>
    private static long? GetInodeSafely(string filePath)
    {
        try
        {
            return FileHelper.GetInode(filePath);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Sauvegarde le cache sur disque
    /// </summary>
    public async Task SaveCacheAsync()
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            var json = JsonSerializer.Serialize(_cache.Values.ToList(), options);
            await File.WriteAllTextAsync(_cacheFilePath, json);
            
            Console.WriteLine($"💾 Cache sauvegardé : {_cache.Count} entrées dans {_cacheFilePath}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️  Impossible de sauvegarder le cache : {ex.Message}");
        }
    }

    /// <summary>
    /// Charge le cache depuis le disque
    /// </summary>
    private void LoadCache()
    {
        try
        {
            if (!File.Exists(_cacheFilePath))
            {
                Console.WriteLine("📂 Aucun cache existant, création d'un nouveau cache");
                return;
            }

            var json = File.ReadAllText(_cacheFilePath);
            var entries = JsonSerializer.Deserialize<List<FileCacheEntry>>(json);
            
            if (entries != null)
            {
                foreach (var entry in entries)
                {
                    _cache[entry.Path] = entry;
                }
                
                Console.WriteLine($"📂 Cache chargé : {_cache.Count} entrées depuis {_cacheFilePath}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️  Impossible de charger le cache : {ex.Message}, création d'un nouveau cache");
            _cache.Clear();
        }
    }

    /// <summary>
    /// Nettoie les entrées du cache pour les fichiers qui n'existent plus
    /// </summary>
    public void CleanupCache()
    {
        var toRemove = new List<string>();
        
        foreach (var kvp in _cache)
        {
            if (!File.Exists(kvp.Key))
            {
                toRemove.Add(kvp.Key);
            }
        }

        foreach (var key in toRemove)
        {
            _cache.Remove(key);
        }

        if (toRemove.Count > 0)
        {
            Console.WriteLine($"🧹 Nettoyage du cache : {toRemove.Count} fichiers supprimés non trouvés");
        }
    }

    /// <summary>
    /// Statistiques du cache avec détails pour gros fichiers
    /// </summary>
    public void PrintCacheStats()
    {
        const long LargeFileSizeThreshold = 100 * 1024 * 1024; // 100 MB
        
        var largeFiles = _cache.Values.Count(e => e.Size > LargeFileSizeThreshold);
        var totalSize = _cache.Values.Sum(e => e.Size);
        var quickHashCount = _cache.Values.Count(e => e.QuickHash != null);
        
        Console.WriteLine($"📊 Statistiques du cache :");
        Console.WriteLine($"   • Entrées totales : {_cache.Count}");
        Console.WriteLine($"   • Gros fichiers (>{LargeFileSizeThreshold/(1024*1024)} MB) : {largeFiles}");
        Console.WriteLine($"   • Fichiers avec quick hash : {quickHashCount}");
        Console.WriteLine($"   • Taille totale des fichiers : {totalSize / (1024.0*1024*1024):F1} GB");
        
        if (File.Exists(_cacheFilePath))
        {
            var cacheFileInfo = new FileInfo(_cacheFilePath);
            Console.WriteLine($"   • Taille du fichier cache : {cacheFileInfo.Length / 1024.0:F1} KB");
        }
    }

    /// <summary>
    /// Obtient le hash d'un fichier avec optimisation pour les gros fichiers
    /// </summary>
    public async Task<string> GetOptimizedHashAsync(string filePath)
    {
        try
        {
            var fileInfo = new FileInfo(filePath);
            const long LargeFileSizeThreshold = 100 * 1024 * 1024; // 100 MB
            
            // Vérifier si le fichier existe dans le cache et s'il est à jour
            if (_cache.TryGetValue(filePath, out var cachedEntry))
            {
                if (cachedEntry.Size == fileInfo.Length && 
                    cachedEntry.LastModified == fileInfo.LastWriteTimeUtc)
                {
                    return cachedEntry.Hash;
                }
            }

            // Pour les gros fichiers, faire d'abord un hash rapide si activé
            bool isLargeFile = fileInfo.Length > LargeFileSizeThreshold;
            string? quickHash = null;
            
            if (isLargeFile)
            {
                quickHash = await ComputeQuickHashAsync(filePath);
                
                // Vérifier si on a déjà un fichier avec le même quick hash et la même taille
                var existingWithSameQuickHash = _cache.Values
                    .FirstOrDefault(e => e.QuickHash == quickHash && e.Size == fileInfo.Length);
                
                if (existingWithSameQuickHash != null)
                {
                    Console.WriteLine($"⚡ Quick hash match trouvé pour {Path.GetFileName(filePath)} ({fileInfo.Length / (1024*1024)} MB)");
                }
            }

            // Calculer le hash complet
            string hash;
            if (isLargeFile)
            {
                hash = await ComputeHashLargeFileAsync(filePath);
                Console.WriteLine($"🔢 Hash calculé pour gros fichier : {Path.GetFileName(filePath)} ({fileInfo.Length / (1024*1024)} MB)");
            }
            else
            {
                hash = await FileHelper.ComputeSha256Async(filePath);
            }
            
            // Mettre à jour le cache
            var newEntry = new FileCacheEntry
            {
                Path = filePath,
                Size = fileInfo.Length,
                LastModified = fileInfo.LastWriteTimeUtc,
                Hash = hash,
                Inode = GetInodeSafely(filePath),
                QuickHash = quickHash,
                QuickHashSize = isLargeFile ? 1024 * 1024 : null // 1 MB
            };
            
            _cache[filePath] = newEntry;
            return hash;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️  Erreur lors du calcul/cache du hash de {filePath} : {ex.Message}");
            throw;
        }
    }

    /// <summary>
    /// Calcule un hash rapide basé sur les premiers et derniers blocs du fichier
    /// </summary>
    private static async Task<string> ComputeQuickHashAsync(string filePath)
    {
        using var sha256 = SHA256.Create();
        await using var stream = File.OpenRead(filePath);
        
        const int QuickHashBlockSize = 1024 * 1024; // 1 MB
        var buffer = new byte[QuickHashBlockSize];
        
        // Lire le premier MB
        var bytesRead = await stream.ReadAsync(buffer);
        sha256.TransformBlock(buffer, 0, bytesRead, null, 0);
        
        // Si le fichier est assez gros, lire aussi le dernier MB
        if (stream.Length > 2 * QuickHashBlockSize)
        {
            stream.Seek(-QuickHashBlockSize, SeekOrigin.End);
            bytesRead = await stream.ReadAsync(buffer);
            sha256.TransformBlock(buffer, 0, bytesRead, null, 0);
        }
        
        // Ajouter la taille du fichier au hash pour éviter les collisions
        var sizeBytes = BitConverter.GetBytes(stream.Length);
        sha256.TransformFinalBlock(sizeBytes, 0, sizeBytes.Length);
        
        return Convert.ToHexString(sha256.Hash ?? Array.Empty<byte>()).ToLowerInvariant();
    }

    /// <summary>
    /// Calcule le hash SHA256 d'un gros fichier avec progression
    /// </summary>
    private static async Task<string> ComputeHashLargeFileAsync(string filePath)
    {
        using var sha256 = SHA256.Create();
        await using var stream = File.OpenRead(filePath);
        
        const int bufferSize = 4 * 1024 * 1024; // 4 MB buffer
        var buffer = new byte[bufferSize];
        
        long totalBytesRead = 0;
        long fileSize = stream.Length;
        var lastProgressUpdate = DateTime.UtcNow;
        
        int bytesRead;
        while ((bytesRead = await stream.ReadAsync(buffer)) > 0)
        {
            totalBytesRead += bytesRead;
            
            if (bytesRead == bufferSize)
            {
                sha256.TransformBlock(buffer, 0, bytesRead, null, 0);
            }
            else
            {
                sha256.TransformFinalBlock(buffer, 0, bytesRead);
                break;
            }
            
            // Afficher la progression toutes les secondes
            if ((DateTime.UtcNow - lastProgressUpdate).TotalSeconds >= 1)
            {
                var progress = (double)totalBytesRead / fileSize * 100;
                Console.WriteLine($"     📈 Progression {Path.GetFileName(filePath)} : {progress:F1}% ({totalBytesRead / (1024*1024)} MB / {fileSize / (1024*1024)} MB)");
                lastProgressUpdate = DateTime.UtcNow;
            }
        }
        
        return Convert.ToHexString(sha256.Hash ?? Array.Empty<byte>()).ToLowerInvariant();
    }
}
