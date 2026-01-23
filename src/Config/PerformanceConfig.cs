using System.Text.Json;
using System.Text.Json.Serialization;

namespace HardlinkAnalyzer;

/// <summary>
/// Configuration des performances pour l'analyse de gros fichiers
/// </summary>
public class PerformanceConfig
{
    /// <summary>
    /// Taille seuil pour considérer un fichier comme "gros" (défaut: 100MB)
    /// </summary>
    [JsonPropertyName("largeFileThresholdMB")]
    public int LargeFileThresholdMB { get; set; } = 100;
    
    /// <summary>
    /// Taille du buffer pour la lecture des gros fichiers (défaut: 4MB)
    /// </summary>
    [JsonPropertyName("bufferSizeMB")]
    public int BufferSizeMB { get; set; } = 4;
    
    /// <summary>
    /// Taille du bloc pour le hash rapide (défaut: 1MB)
    /// </summary>
    [JsonPropertyName("quickHashBlockSizeMB")]
    public int QuickHashBlockSizeMB { get; set; } = 1;
    
    /// <summary>
    /// Nombre maximum de threads pour le traitement parallèle des petits fichiers
    /// </summary>
    [JsonPropertyName("maxParallelism")]
    public int MaxParallelism { get; set; } = Environment.ProcessorCount;
    
    /// <summary>
    /// Interval en secondes pour afficher la progression (défaut: 1s)
    /// </summary>
    [JsonPropertyName("progressUpdateIntervalSeconds")]
    public int ProgressUpdateIntervalSeconds { get; set; } = 1;
    
    /// <summary>
    /// Activer le hash rapide pour pré-filtrer les gros fichiers
    /// </summary>
    [JsonPropertyName("enableQuickHash")]
    public bool EnableQuickHash { get; set; } = true;
    
    /// <summary>
    /// Nettoyer automatiquement le cache au démarrage
    /// </summary>
    [JsonPropertyName("autoCleanCache")]
    public bool AutoCleanCache { get; set; } = true;
    
    /// <summary>
    /// Seuil pour déclencher un nettoyage automatique du cache (nombre d'entrées)
    /// </summary>
    [JsonPropertyName("cacheCleanupThreshold")]
    public int CacheCleanupThreshold { get; set; } = 10000;

    /// <summary>
    /// Charge la configuration depuis un fichier JSON ou utilise les valeurs par défaut
    /// </summary>
    public static PerformanceConfig Load(string directory = ".")
    {
        var configPath = Path.Combine(directory, "hardlink-performance.json");
        
        if (!File.Exists(configPath))
        {
            var defaultConfig = new PerformanceConfig();
            defaultConfig.Save(directory);
            Console.WriteLine($"⚙️  Configuration par défaut créée : {configPath}");
            return defaultConfig;
        }

        try
        {
            var json = File.ReadAllText(configPath);
            var config = JsonSerializer.Deserialize<PerformanceConfig>(json);
            
            if (config != null)
            {
                Console.WriteLine($"⚙️  Configuration chargée depuis : {configPath}");
                return config;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️  Erreur lors du chargement de la configuration : {ex.Message}");
            Console.WriteLine("⚙️  Utilisation de la configuration par défaut");
        }

        return new PerformanceConfig();
    }

    /// <summary>
    /// Sauvegarde la configuration dans un fichier JSON
    /// </summary>
    public void Save(string directory = ".")
    {
        var configPath = Path.Combine(directory, "hardlink-performance.json");
        
        try
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };
            
            var json = JsonSerializer.Serialize(this, options);
            File.WriteAllText(configPath, json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️  Impossible de sauvegarder la configuration : {ex.Message}");
        }
    }

    /// <summary>
    /// Affiche la configuration actuelle
    /// </summary>
    public void PrintConfig()
    {
        Console.WriteLine("⚙️  Configuration de performance actuelle :");
        Console.WriteLine($"   • Seuil gros fichiers : {LargeFileThresholdMB} MB");
        Console.WriteLine($"   • Taille buffer lecture : {BufferSizeMB} MB");
        Console.WriteLine($"   • Taille bloc hash rapide : {QuickHashBlockSizeMB} MB");
        Console.WriteLine($"   • Parallélisme max : {MaxParallelism} threads");
        Console.WriteLine($"   • Interval progression : {ProgressUpdateIntervalSeconds}s");
        Console.WriteLine($"   • Hash rapide activé : {(EnableQuickHash ? "✅" : "❌")}");
        Console.WriteLine($"   • Nettoyage auto cache : {(AutoCleanCache ? "✅" : "❌")}");
        Console.WriteLine($"   • Seuil nettoyage cache : {CacheCleanupThreshold} entrées");
    }

    /// <summary>
    /// Valide et ajuste la configuration si nécessaire
    /// </summary>
    public void Validate()
    {
        if (LargeFileThresholdMB < 1) LargeFileThresholdMB = 1;
        if (BufferSizeMB < 1) BufferSizeMB = 1;
        if (QuickHashBlockSizeMB < 1) QuickHashBlockSizeMB = 1;
        if (MaxParallelism < 1) MaxParallelism = 1;
        if (ProgressUpdateIntervalSeconds < 1) ProgressUpdateIntervalSeconds = 1;
        if (CacheCleanupThreshold < 100) CacheCleanupThreshold = 100;
        
        // Limiter le parallélisme à un nombre raisonnable
        if (MaxParallelism > Environment.ProcessorCount * 2)
        {
            MaxParallelism = Environment.ProcessorCount * 2;
        }
    }
}
