using System.Collections.Concurrent;
using System.Diagnostics;

namespace HardlinkAnalyzer;

/// <summary>
/// Analyseur de hard links optimisé pour les gros fichiers
/// </summary>
public partial class OptimizedHardlinkAnalyzer
{
    private readonly FileHashCache _cache;
    
    public OptimizedHardlinkAnalyzer(string cacheDirectory = ".")
    {
        _cache = new FileHashCache(cacheDirectory);
    }

    /// <summary>
    /// Analyse deux répertoires de manière optimisée et génère un plan de correction
    /// </summary>
    public async Task AnalyzeAndGeneratePlanAsync(string dirA, string dirB)
    {
        Console.WriteLine("🔍 Analyse optimisée des répertoires...");
        var stopwatch = Stopwatch.StartNew();

        // Phase 1: Découverte et tri des fichiers par taille
        Console.WriteLine("\n📂 Phase 1: Découverte des fichiers...");
        var filesA = await DiscoverFilesAsync(dirA, "A");
        var filesB = await DiscoverFilesAsync(dirB, "B");

        Console.WriteLine($"   • Répertoire A : {filesA.Count} fichiers");
        Console.WriteLine($"   • Répertoire B : {filesB.Count} fichiers");

        // Regrouper par taille pour optimiser (même taille = candidats potentiels)
        var groupsBySize = GroupFilesBySize(filesA, filesB);
        Console.WriteLine($"   • {groupsBySize.Count} groupes de tailles distinctes");

        // Phase 2: Calcul des hashes avec parallélisme optimisé
        Console.WriteLine("\n🔢 Phase 2: Calcul des hashes optimisé...");
        var hashToFiles = await ComputeHashesOptimizedAsync(groupsBySize);

        // Phase 3: Détection des hard links existants
        Console.WriteLine("\n🔗 Phase 3: Détection des hard links existants...");
        var existingLinks = await DetectExistingHardLinksAsync(hashToFiles);

        // Phase 4: Détection des fichiers uniques
        Console.WriteLine("\n🔍 Phase 4: Détection des fichiers uniques...");
        var uniqueFiles = DetectUniqueFiles(hashToFiles, filesA, filesB);

        // Phase 5: Génération du plan
        Console.WriteLine("\n📋 Phase 5: Génération du plan de correction...");
        await GenerateFixPlanAsync(hashToFiles, existingLinks, uniqueFiles);

        // Statistiques finales
        stopwatch.Stop();
        Console.WriteLine($"\n⏱️  Analyse terminée en {stopwatch.Elapsed.TotalSeconds:F1} secondes");
        
        // Sauvegarder le cache
        await _cache.SaveCacheAsync();
        _cache.PrintCacheStats();
    }

    /// <summary>
    /// Découvre tous les fichiers dans un répertoire de manière asynchrone
    /// </summary>
    private static async Task<List<FileMetadata>> DiscoverFilesAsync(string directory, string source)
    {
        return await Task.Run(() =>
        {
            var files = new List<FileMetadata>();
            
            try
            {
                var allFiles = Directory.GetFiles(directory, "*", SearchOption.AllDirectories);
                Console.WriteLine($"   • {source}: Analyse de {allFiles.Length} fichiers...");

                foreach (var filePath in allFiles)
                {
                    try
                    {
                        var fileInfo = new FileInfo(filePath);
                        files.Add(new FileMetadata
                        {
                            Path = filePath,
                            Size = fileInfo.Length,
                            LastModified = fileInfo.LastWriteTimeUtc,
                            Source = source
                        });
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"⚠️  Impossible d'accéder à {filePath} : {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Erreur lors de l'analyse du répertoire {directory} : {ex.Message}");
            }

            return files;
        });
    }

    /// <summary>
    /// Regroupe les fichiers par taille pour optimiser le traitement
    /// </summary>
    private static Dictionary<long, List<FileMetadata>> GroupFilesBySize(
        List<FileMetadata> filesA, 
        List<FileMetadata> filesB)
    {
        var groupsBySize = new Dictionary<long, List<FileMetadata>>();

        foreach (var file in filesA.Concat(filesB))
        {
            if (!groupsBySize.ContainsKey(file.Size))
            {
                groupsBySize[file.Size] = new List<FileMetadata>();
            }
            groupsBySize[file.Size].Add(file);
        }

        // Filtrer les groupes qui ont des fichiers des deux sources
        var relevantGroups = groupsBySize
            .Where(kvp => kvp.Value.Any(f => f.Source == "A") && kvp.Value.Any(f => f.Source == "B"))
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

        var filteredFiles = groupsBySize.Values.SelectMany(files => files).Count();
        var relevantFiles = relevantGroups.Values.SelectMany(files => files).Count();
        
        Console.WriteLine($"   • Fichiers candidats pour comparaison : {relevantFiles}/{filteredFiles}");
        
        return relevantGroups;
    }

    /// <summary>
    /// Calcule les hashes de manière optimisée avec parallélisme intelligent
    /// </summary>
    private async Task<Dictionary<string, List<FileMetadata>>> ComputeHashesOptimizedAsync(
        Dictionary<long, List<FileMetadata>> groupsBySize)
    {
        var hashToFiles = new ConcurrentDictionary<string, List<FileMetadata>>();
        var totalFiles = groupsBySize.Values.SelectMany(files => files).Count();
        var processedFiles = 0;

        // Trier les groupes par taille (traiter d'abord les petits fichiers)
        var sortedGroups = groupsBySize.OrderBy(kvp => kvp.Key).ToList();
        
        // Déterminer le niveau de parallélisme optimal
        var largeFileThreshold = 100 * 1024 * 1024; // 100 MB
        var maxParallelism = Environment.ProcessorCount;

        foreach (var (size, files) in sortedGroups)
        {
            Console.WriteLine($"   • Traitement des fichiers de {size / (1024.0 * 1024):F1} MB ({files.Count} fichiers)...");

            if (size > largeFileThreshold)
            {
                // Pour les gros fichiers : traitement séquentiel pour éviter la saturation I/O
                foreach (var file in files)
                {
                    await ProcessFileAsync(file, hashToFiles);
                    processedFiles++;
                    
                    if (processedFiles % 10 == 0 || size > largeFileThreshold)
                    {
                        var progress = (double)processedFiles / totalFiles * 100;
                        Console.WriteLine($"     📈 Progression globale : {progress:F1}% ({processedFiles}/{totalFiles})");
                    }
                }
            }
            else
            {
                // Pour les petits fichiers : traitement parallèle
                var semaphore = new SemaphoreSlim(maxParallelism);
                var tasks = files.Select(async file =>
                {
                    await semaphore.WaitAsync();
                    try
                    {
                        await ProcessFileAsync(file, hashToFiles);
                        Interlocked.Increment(ref processedFiles);
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                });

                await Task.WhenAll(tasks);
                
                var progress = (double)processedFiles / totalFiles * 100;
                Console.WriteLine($"     📈 Progression : {progress:F1}% ({processedFiles}/{totalFiles})");
            }
        }

        // Convertir en dictionnaire normal
        return hashToFiles.ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
    }

    /// <summary>
    /// Traite un fichier individuel avec optimisations (calcul du hash et ajout à la collection)
    /// </summary>
    private async Task ProcessFileAsync(
        FileMetadata file, 
        ConcurrentDictionary<string, List<FileMetadata>> hashToFiles)
    {
        try
        {
            var hash = await _cache.GetOptimizedHashAsync(file.Path);
            file.Hash = hash;

            hashToFiles.AddOrUpdate(hash,
                new List<FileMetadata> { file },
                (_, existing) =>
                {
                    lock (existing)
                    {
                        existing.Add(file);
                        return existing;
                    }
                });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️  Erreur lors du traitement de {file.Path} : {ex.Message}");
        }
    }

    /// <summary>
    /// Détecte les hard links existants
    /// </summary>
    private static async Task<HashSet<string>> DetectExistingHardLinksAsync(
        Dictionary<string, List<FileMetadata>> hashToFiles)
    {
        return await Task.Run(() =>
        {
            var existingLinks = new HashSet<string>();
            
            foreach (var (hash, files) in hashToFiles.Where(kvp => kvp.Value.Count > 1))
            {
                var groups = files.GroupBy(f => f.Source).ToList();
                if (groups.Count != 2) continue;

                var filesA = groups.First(g => g.Key == "A").ToList();
                var filesB = groups.First(g => g.Key == "B").ToList();

                foreach (var fileA in filesA)
                {
                    foreach (var fileB in filesB)
                    {
                        if (HardlinkCorrector.AreHardLinked(fileA.Path, fileB.Path))
                        {
                            existingLinks.Add($"{fileA.Path}|{fileB.Path}");
                        }
                    }
                }
            }

            Console.WriteLine($"   • {existingLinks.Count} liens existants détectés");
            return existingLinks;
        });
    }

    /// <summary>
    /// Détecte les fichiers présents dans A mais absents de B et vice versa
    /// </summary>
    private static UniqueFilesReport DetectUniqueFiles(
        Dictionary<string, List<FileMetadata>> hashToFiles,
        List<FileMetadata> filesA,
        List<FileMetadata> filesB)
    {
        // Créer des sets des hashes présents dans chaque source
        var hashesA = new HashSet<string>(filesA.Where(f => f.Hash != null).Select(f => f.Hash!));
        var hashesB = new HashSet<string>(filesB.Where(f => f.Hash != null).Select(f => f.Hash!));

        // Fichiers uniques à A (présents dans A mais pas dans B)
        var uniqueToA = new List<FileMetadata>();
        var uniqueToB = new List<FileMetadata>();

        foreach (var file in filesA.Where(f => f.Hash != null))
        {
            if (!hashesB.Contains(file.Hash!))
            {
                uniqueToA.Add(file);
            }
        }

        foreach (var file in filesB.Where(f => f.Hash != null))
        {
            if (!hashesA.Contains(file.Hash!))
            {
                uniqueToB.Add(file);
            }
        }

        var report = new UniqueFilesReport
        {
            UniqueToA = uniqueToA,
            UniqueToB = uniqueToB,
            TotalSizeUniqueToA = uniqueToA.Sum(f => f.Size),
            TotalSizeUniqueToB = uniqueToB.Sum(f => f.Size)
        };

        Console.WriteLine($"   • Fichiers uniques à A : {uniqueToA.Count} ({report.TotalSizeUniqueToA / (1024.0*1024*1024):F2} GB)");
        Console.WriteLine($"   • Fichiers uniques à B : {uniqueToB.Count} ({report.TotalSizeUniqueToB / (1024.0*1024*1024):F2} GB)");
        
        return report;
    }

    /// <summary>
    /// Génère le plan de correction avec informations sur les fichiers uniques
    /// </summary>
    private static async Task GenerateFixPlanAsync(
        Dictionary<string, List<FileMetadata>> hashToFiles,
        HashSet<string> existingLinks,
        UniqueFilesReport uniqueFiles)
    {
        await Task.Run(() =>
        {
            var planFile = "hardlink_fix_plan.txt";
            var uniqueReportFile = "unique_files_report.txt";
            
            // Générer le plan de hardlinks
            using (var writer = new StreamWriter(planFile))
            {
                writer.WriteLine($"# Plan de correction des hard links");
                writer.WriteLine($"# Généré le : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                writer.WriteLine($"# Fichiers analysés avec cache optimisé pour gros fichiers");
                writer.WriteLine();

                int totalDuplicates = 0;
                long totalSpaceSaved = 0;

                foreach (var (hash, files) in hashToFiles.Where(kvp => kvp.Value.Count > 1))
                {
                    var groups = files.GroupBy(f => f.Source).ToList();
                    if (groups.Count != 2) continue;

                    var filesA = groups.First(g => g.Key == "A").ToList();
                    var filesB = groups.First(g => g.Key == "B").ToList();

                    foreach (var fileA in filesA)
                    {
                        foreach (var fileB in filesB)
                        {
                            var linkKey = $"{fileA.Path}|{fileB.Path}";
                            if (!existingLinks.Contains(linkKey))
                            {
                                writer.WriteLine($"LINK|{fileA.Path}|{fileB.Path}|{fileA.Size}");
                                totalDuplicates++;
                                totalSpaceSaved += fileA.Size;
                            }
                        }
                    }
                }

                writer.WriteLine();
                writer.WriteLine($"# Statistiques :");
                writer.WriteLine($"# - Liens à créer : {totalDuplicates}");
                writer.WriteLine($"# - Espace récupérable : {totalSpaceSaved / (1024.0 * 1024 * 1024):F2} GB");
                
                Console.WriteLine($"📝 Plan généré : {planFile}");
                Console.WriteLine($"   • {totalDuplicates} liens à créer");
                Console.WriteLine($"   • {totalSpaceSaved / (1024.0 * 1024 * 1024):F2} GB récupérables");
            }

            // Générer le rapport des fichiers uniques
            using (var writer = new StreamWriter(uniqueReportFile))
            {
                writer.WriteLine($"# Rapport des fichiers uniques");
                writer.WriteLine($"# Généré le : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                writer.WriteLine();
                
                writer.WriteLine($"## Fichiers présents uniquement dans le répertoire A ({uniqueFiles.UniqueToA.Count} fichiers)");
                writer.WriteLine($"## Taille totale : {uniqueFiles.TotalSizeUniqueToA / (1024.0 * 1024 * 1024):F2} GB");
                writer.WriteLine();
                
                foreach (var file in uniqueFiles.UniqueToA.OrderByDescending(f => f.Size))
                {
                    writer.WriteLine($"A_UNIQUE|{file.Path}|{file.Size}|{file.Size / (1024.0 * 1024):F1} MB");
                }
                
                writer.WriteLine();
                writer.WriteLine($"## Fichiers présents uniquement dans le répertoire B ({uniqueFiles.UniqueToB.Count} fichiers)");
                writer.WriteLine($"## Taille totale : {uniqueFiles.TotalSizeUniqueToB / (1024.0 * 1024 * 1024):F2} GB");
                writer.WriteLine();
                
                foreach (var file in uniqueFiles.UniqueToB.OrderByDescending(f => f.Size))
                {
                    writer.WriteLine($"B_UNIQUE|{file.Path}|{file.Size}|{file.Size / (1024.0 * 1024):F1} MB");
                }
            }

            Console.WriteLine($"📊 Rapport généré : {uniqueReportFile}");
            Console.WriteLine($"   • {uniqueFiles.UniqueToA.Count} fichiers uniques à A");
            Console.WriteLine($"   • {uniqueFiles.UniqueToB.Count} fichiers uniques à B");
        });
    }
}

/// <summary>
/// Métadonnées d'un fichier pour l'analyse
/// </summary>
public class FileMetadata
{
    public required string Path { get; init; }
    public required long Size { get; init; }
    public required DateTime LastModified { get; init; }
    public required string Source { get; init; }
    public string? Hash { get; set; }
}

/// <summary>
/// Rapport des fichiers uniques entre deux répertoires
/// </summary>
public class UniqueFilesReport
{
    public List<FileMetadata> UniqueToA { get; init; } = new();
    public List<FileMetadata> UniqueToB { get; init; } = new();
    public long TotalSizeUniqueToA { get; init; }
    public long TotalSizeUniqueToB { get; init; }
}
