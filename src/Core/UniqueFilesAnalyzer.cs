using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace HardlinkAnalyzer;

/// <summary>
/// Analyseur spécialisé pour les fichiers uniques entre deux répertoires
/// </summary>
public class UniqueFilesAnalyzer
{
    private readonly FileHashCache _cache;
    private readonly FileFilter _fileFilter;
    
    public UniqueFilesAnalyzer(string cacheDirectory = ".", FileFilter? fileFilter = null)
    {
        _cache = new FileHashCache(cacheDirectory);
        _fileFilter = fileFilter ?? new FileFilter();
    }

    /// <summary>
    /// Analyse uniquement les fichiers uniques entre deux répertoires
    /// </summary>
    public async Task AnalyzeUniqueFilesAsync(string dirA, string dirB)
    {
        Console.WriteLine("🔍 Analyse spécialisée des fichiers uniques...");
        _fileFilter.PrintFilterInfo();
        var stopwatch = Stopwatch.StartNew();

        // Phase 1: Découverte des fichiers
        Console.WriteLine("\n📂 Phase 1: Découverte des fichiers...");
        var filesA = await DiscoverFilesAsync(dirA, "A");
        var filesB = await DiscoverFilesAsync(dirB, "B");

        Console.WriteLine($"   • Répertoire A : {filesA.Count} fichiers");
        Console.WriteLine($"   • Répertoire B : {filesB.Count} fichiers");

        // Phase 2: Calcul des hashes
        Console.WriteLine("\n🔢 Phase 2: Calcul des hashes...");
        await ComputeHashesAsync(filesA);
        await ComputeHashesAsync(filesB);

        // Phase 3: Analyse des fichiers uniques
        Console.WriteLine("\n🔍 Phase 3: Détection des fichiers uniques...");
        var uniqueFiles = AnalyzeUniqueFiles(filesA, filesB);

        // Phase 4: Génération du rapport
        Console.WriteLine("\n📊 Phase 4: Génération du rapport...");
        await GenerateUniqueFilesReportAsync(uniqueFiles, dirA, dirB);

        // Statistiques finales
        stopwatch.Stop();
        Console.WriteLine($"\n⏱️  Analyse terminée en {stopwatch.Elapsed.TotalSeconds:F1} secondes");
        
        // Sauvegarder le cache
        await _cache.SaveCacheAsync();
    }

    /// <summary>
    /// Découvre tous les fichiers dans un répertoire avec filtrage des extensions
    /// </summary>
    private async Task<List<UniqueFileMetadata>> DiscoverFilesAsync(string directory, string source)
    {
        return await Task.Run(() =>
        {
            var files = new List<UniqueFileMetadata>();
            
            try
            {
                var allFiles = Directory.GetFiles(directory, "*", SearchOption.AllDirectories);
                
                // Appliquer le filtre d'extensions
                var filteredFiles = _fileFilter.FilterFiles(allFiles).ToArray();
                var excludedCount = allFiles.Length - filteredFiles.Length;
                
                if (excludedCount > 0)
                {
                    Console.WriteLine($"   • {source}: {allFiles.Length} fichiers découverts, {excludedCount} exclus, {filteredFiles.Length} analysés");
                }
                else
                {
                    Console.WriteLine($"   • {source}: {filteredFiles.Length} fichiers découverts");
                }

                foreach (var filePath in filteredFiles)
                {
                    try
                    {
                        var fileInfo = new FileInfo(filePath);
                        files.Add(new UniqueFileMetadata
                        {
                            Path = filePath,
                            RelativePath = Path.GetRelativePath(directory, filePath),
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
    /// Calcule les hashes pour une liste de fichiers
    /// </summary>
    private async Task ComputeHashesAsync(List<UniqueFileMetadata> files)
    {
        var totalFiles = files.Count;
        var processedFiles = 0;

        var semaphore = new SemaphoreSlim(Environment.ProcessorCount);
        var tasks = files.Select(async file =>
        {
            await semaphore.WaitAsync();
            try
            {
                file.Hash = await _cache.GetOptimizedHashAsync(file.Path);
                Interlocked.Increment(ref processedFiles);
                
                if (processedFiles % 100 == 0)
                {
                    var progress = (double)processedFiles / totalFiles * 100;
                    Console.WriteLine($"     📈 Progression : {progress:F1}% ({processedFiles}/{totalFiles})");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️  Erreur lors du traitement de {file.Path} : {ex.Message}");
            }
            finally
            {
                semaphore.Release();
            }
        });

        await Task.WhenAll(tasks);
        Console.WriteLine($"     📈 Hashes calculés : {processedFiles}/{totalFiles} fichiers");
    }

    /// <summary>
    /// Analyse les fichiers uniques entre les deux répertoires
    /// </summary>
    private static UniqueFilesReport AnalyzeUniqueFiles(
        List<UniqueFileMetadata> filesA, 
        List<UniqueFileMetadata> filesB)
    {
        // Créer des dictionnaires hash -> fichiers
        var hashesA = filesA.Where(f => f.Hash != null)
                            .GroupBy(f => f.Hash!)
                            .ToDictionary(g => g.Key, g => g.ToList());
        
        var hashesB = filesB.Where(f => f.Hash != null)
                            .GroupBy(f => f.Hash!)
                            .ToDictionary(g => g.Key, g => g.ToList());

        // Fichiers uniques à A
        var uniqueToA = new List<UniqueFileMetadata>();
        foreach (var kvp in hashesA)
        {
            if (!hashesB.ContainsKey(kvp.Key))
            {
                uniqueToA.AddRange(kvp.Value);
            }
        }

        // Fichiers uniques à B
        var uniqueToB = new List<UniqueFileMetadata>();
        foreach (var kvp in hashesB)
        {
            if (!hashesA.ContainsKey(kvp.Key))
            {
                uniqueToB.AddRange(kvp.Value);
            }
        }

        // Fichiers communs (même hash dans les deux répertoires)
        var commonFiles = new List<(List<UniqueFileMetadata> FilesA, List<UniqueFileMetadata> FilesB)>();
        foreach (var kvp in hashesA)
        {
            if (hashesB.TryGetValue(kvp.Key, out var filesInB))
            {
                commonFiles.Add((kvp.Value, filesInB));
            }
        }

        var report = new UniqueFilesReport
        {
            UniqueToA = uniqueToA.Cast<FileMetadata>().ToList(),
            UniqueToB = uniqueToB.Cast<FileMetadata>().ToList(),
            TotalSizeUniqueToA = uniqueToA.Sum(f => f.Size),
            TotalSizeUniqueToB = uniqueToB.Sum(f => f.Size)
        };

        Console.WriteLine($"   • Fichiers uniques à A : {uniqueToA.Count} ({report.TotalSizeUniqueToA / (1024.0*1024*1024):F2} GB)");
        Console.WriteLine($"   • Fichiers uniques à B : {uniqueToB.Count} ({report.TotalSizeUniqueToB / (1024.0*1024*1024):F2} GB)");
        Console.WriteLine($"   • Fichiers communs : {commonFiles.Sum(c => c.FilesA.Count + c.FilesB.Count)} fichiers");

        return report;
    }

    /// <summary>
    /// Génère un rapport détaillé des fichiers uniques
    /// </summary>
    private static async Task GenerateUniqueFilesReportAsync(
        UniqueFilesReport report, 
        string dirA, 
        string dirB)
    {
        var reportFile = "unique_files_report.txt";
        
        await Task.Run(() =>
        {
            using var writer = new StreamWriter(reportFile);
            
            writer.WriteLine($"# Rapport détaillé des fichiers uniques");
            writer.WriteLine($"# Généré le : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            writer.WriteLine($"# Répertoire A : {Path.GetFullPath(dirA)}");
            writer.WriteLine($"# Répertoire B : {Path.GetFullPath(dirB)}");
            writer.WriteLine();

            // Section des fichiers uniques à A
            writer.WriteLine($"## FICHIERS UNIQUES AU RÉPERTOIRE A ({report.UniqueToA.Count} fichiers)");
            writer.WriteLine($"## Taille totale : {report.TotalSizeUniqueToA / (1024.0 * 1024 * 1024):F2} GB");
            writer.WriteLine($"## Ces fichiers sont présents dans A mais absents de B");
            writer.WriteLine();

            var uniqueA = report.UniqueToA.OrderByDescending(f => f.Size);
            foreach (var file in uniqueA)
            {
                var relativePath = Path.GetRelativePath(dirA, file.Path);
                writer.WriteLine($"A_UNIQUE|{relativePath}|{file.Size}|{file.Size / (1024.0 * 1024):F1} MB|{file.LastModified:yyyy-MM-dd HH:mm:ss}");
            }

            writer.WriteLine();
            writer.WriteLine($"## FICHIERS UNIQUES AU RÉPERTOIRE B ({report.UniqueToB.Count} fichiers)");
            writer.WriteLine($"## Taille totale : {report.TotalSizeUniqueToB / (1024.0 * 1024 * 1024):F2} GB");
            writer.WriteLine($"## Ces fichiers sont présents dans B mais absents de A");
            writer.WriteLine();

            var uniqueB = report.UniqueToB.OrderByDescending(f => f.Size);
            foreach (var file in uniqueB)
            {
                var relativePath = Path.GetRelativePath(dirB, file.Path);
                writer.WriteLine($"B_UNIQUE|{relativePath}|{file.Size}|{file.Size / (1024.0 * 1024):F1} MB|{file.LastModified:yyyy-MM-dd HH:mm:ss}");
            }

            // Résumé
            writer.WriteLine();
            writer.WriteLine("## RÉSUMÉ");
            writer.WriteLine($"Total fichiers uniques à A : {report.UniqueToA.Count}");
            writer.WriteLine($"Total fichiers uniques à B : {report.UniqueToB.Count}");
            writer.WriteLine($"Espace total des fichiers uniques à A : {report.TotalSizeUniqueToA / (1024.0 * 1024 * 1024):F2} GB");
            writer.WriteLine($"Espace total des fichiers uniques à B : {report.TotalSizeUniqueToB / (1024.0 * 1024 * 1024):F2} GB");
            
            var totalUniqueSize = report.TotalSizeUniqueToA + report.TotalSizeUniqueToB;
            writer.WriteLine($"Espace total des différences : {totalUniqueSize / (1024.0 * 1024 * 1024):F2} GB");
        });

        Console.WriteLine($"📊 Rapport détaillé généré : {reportFile}");
        Console.WriteLine($"   • {report.UniqueToA.Count} fichiers uniques à A");
        Console.WriteLine($"   • {report.UniqueToB.Count} fichiers uniques à B");
        
        var totalUniqueSize = report.TotalSizeUniqueToA + report.TotalSizeUniqueToB;
        Console.WriteLine($"   • {totalUniqueSize / (1024.0 * 1024 * 1024):F2} GB de différences totales");
    }

    /// <summary>
    /// Crée des hard links pour les fichiers uniques du répertoire A vers le répertoire B en conservant l'arborescence
    /// </summary>
    public async Task<bool> LinkUniqueFilesFromAToB(string dirA, string dirB, bool dryRun = false, bool autoConfirm = false)
    {
        Console.WriteLine("� Création de hard links pour fichiers uniques de A vers B...");
        var stopwatch = Stopwatch.StartNew();

        try
        {
            // Phase 1: Analyse des fichiers uniques
            Console.WriteLine("\n📂 Phase 1: Analyse des fichiers uniques...");
            var filesA = await DiscoverFilesAsync(dirA, "A");
            var filesB = await DiscoverFilesAsync(dirB, "B");

            await ComputeHashesAsync(filesA);
            await ComputeHashesAsync(filesB);

            var uniqueFiles = AnalyzeUniqueFiles(filesA, filesB);

            if (uniqueFiles.UniqueToA.Count == 0)
            {
                Console.WriteLine("ℹ️  Aucun fichier unique trouvé dans le répertoire A");
                return true;
            }

            // Phase 2: Planification des hard links
            Console.WriteLine($"\n📋 Phase 2: Planification des hard links ({uniqueFiles.UniqueToA.Count} fichiers)...");
            var linkPlan = await CreateLinkPlan(uniqueFiles.UniqueToA, dirA, dirB);

            // Phase 3: Affichage du plan
            DisplayLinkPlan(linkPlan, dryRun);

            if (dryRun)
            {
                Console.WriteLine("\n🔍 Mode simulation activé - aucun hard link créé");
                return true;
            }

            // Phase 4: Confirmation utilisateur
            if (!autoConfirm && !GetUserConfirmation(linkPlan))
            {
                Console.WriteLine("❌ Création de hard links annulée par l'utilisateur");
                return false;
            }

            // Phase 5: Exécution de la création des hard links
            Console.WriteLine("\n� Phase 5: Création des hard links...");
            var success = ExecuteLinkPlan(linkPlan);

            stopwatch.Stop();
            Console.WriteLine($"\n⏱️  Création des hard links terminée en {stopwatch.Elapsed.TotalSeconds:F1} secondes");

            return success;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Erreur lors de la création des hard links : {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Crée un plan de création de hard links détaillé
    /// </summary>
    private static async Task<LinkPlan> CreateLinkPlan(List<FileMetadata> uniqueFiles, string sourceDir, string targetDir)
    {
        var plan = new LinkPlan
        {
            SourceDirectory = sourceDir,
            TargetDirectory = targetDir,
            Files = new List<LinkFileInfo>()
        };

        foreach (var file in uniqueFiles)
        {
            var relativePath = Path.GetRelativePath(sourceDir, file.Path);
            var targetPath = Path.Combine(targetDir, relativePath);
            var targetDirectory = Path.GetDirectoryName(targetPath)!;

            var linkInfo = new LinkFileInfo
            {
                SourcePath = file.Path,
                TargetPath = targetPath,
                TargetDirectory = targetDirectory,
                RelativePath = relativePath,
                Size = file.Size,
                LastModified = file.LastModified,
                DirectoryExists = Directory.Exists(targetDirectory),
                TargetFileExists = File.Exists(targetPath)
            };

            plan.Files.Add(linkInfo);
        }

        // Calculer les statistiques
        plan.TotalFiles = plan.Files.Count;
        plan.TotalSize = plan.Files.Sum(f => f.Size);
        plan.DirectoriesToCreate = plan.Files.Where(f => !f.DirectoryExists).Select(f => f.TargetDirectory).Distinct().Count();
        plan.FilesToOverwrite = plan.Files.Count(f => f.TargetFileExists);

        return await Task.FromResult(plan);
    }

    /// <summary>
    /// Affiche le plan de création de hard links
    /// </summary>
    private static void DisplayLinkPlan(LinkPlan plan, bool dryRun)
    {
        Console.WriteLine($"\n📊 Plan de création de hard links {(dryRun ? "(SIMULATION)" : "")}:");
        Console.WriteLine($"   • Source : {plan.SourceDirectory}");
        Console.WriteLine($"   • Destination : {plan.TargetDirectory}");
        Console.WriteLine($"   • Hard links à créer : {plan.TotalFiles}");
        Console.WriteLine($"   • Espace économisé : {plan.TotalSize / (1024.0 * 1024 * 1024):F2} GB");
        Console.WriteLine($"   • Répertoires à créer : {plan.DirectoriesToCreate}");
        Console.WriteLine($"   • Fichiers à écraser : {plan.FilesToOverwrite}");

        if (plan.FilesToOverwrite > 0)
        {
            Console.WriteLine("⚠️  Attention : des fichiers existants seront écrasés !");
        }

        // Afficher quelques exemples de fichiers
        Console.WriteLine("\n📋 Exemples de hard links à créer:");
        var examples = plan.Files.OrderByDescending(f => f.Size).Take(5);
        foreach (var file in examples)
        {
            var sizeStr = file.Size > 1024 * 1024 ? $"{file.Size / (1024.0 * 1024):F1} MB" : $"{file.Size / 1024.0:F1} KB";
            var status = file.TargetFileExists ? " [ÉCRASEMENT]" : "";
            Console.WriteLine($"   • {file.RelativePath} ({sizeStr}){status}");
        }

        if (plan.Files.Count > 5)
        {
            Console.WriteLine($"   ... et {plan.Files.Count - 5} autres fichiers");
        }

        if (!dryRun)
        {
            Console.WriteLine("\n💡 Avantages des hard links:");
            Console.WriteLine("   • Économie d'espace disque (0 octets supplémentaires)");
            Console.WriteLine("   • Synchronisation automatique des modifications");
            Console.WriteLine("   • Performance optimale (pas de duplication)");
        }
    }

    /// <summary>
    /// Demande confirmation à l'utilisateur pour la création de hard links
    /// </summary>
    private static bool GetUserConfirmation(LinkPlan plan)
    {
        Console.WriteLine();
        if (plan.FilesToOverwrite > 0)
        {
            Console.WriteLine($"⚠️  ATTENTION : {plan.FilesToOverwrite} fichiers existants seront écrasés !");
        }
        
        Console.WriteLine($"💾 Espace disque économisé : {plan.TotalSize / (1024.0 * 1024 * 1024):F2} GB");
        Console.Write("❓ Voulez-vous procéder à la création des hard links ? (o/N) : ");
        var response = Console.ReadLine()?.Trim().ToLowerInvariant();
        return response == "o" || response == "oui" || response == "y" || response == "yes";
    }

    /// <summary>
    /// Exécute le plan de création de hard links
    /// </summary>
    private static bool ExecuteLinkPlan(LinkPlan plan)
    {
        var successCount = 0;
        var errorCount = 0;
        var processedSize = 0L;

        // Créer les répertoires nécessaires
        var directoriesToCreate = plan.Files.Where(f => !f.DirectoryExists)
                                           .Select(f => f.TargetDirectory)
                                           .Distinct()
                                           .ToList();

        foreach (var dir in directoriesToCreate)
        {
            try
            {
                Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Impossible de créer le répertoire {dir} : {ex.Message}");
                errorCount++;
            }
        }

        // Créer les hard links (traitement séquentiel pour éviter les conflits)
        var lastProgressUpdate = DateTime.UtcNow;

        foreach (var fileInfo in plan.Files)
        {
            try
            {
                // Supprimer le fichier de destination s'il existe (nécessaire pour les hard links)
                if (fileInfo.TargetFileExists)
                {
                    File.Delete(fileInfo.TargetPath);
                }

                // Créer le hard link
                var success = HardlinkCorrector.CreateHardLinkCrossPlatform(fileInfo.SourcePath, fileInfo.TargetPath);
                
                if (success)
                {
                    successCount++;
                    processedSize += fileInfo.Size;
                    
                    // Progression toutes les secondes
                    if ((DateTime.UtcNow - lastProgressUpdate).TotalSeconds >= 1)
                    {
                        var progress = (double)successCount / plan.TotalFiles * 100;
                        var processedGB = processedSize / (1024.0 * 1024 * 1024);
                        Console.WriteLine($"     📈 Progression : {progress:F1}% ({successCount}/{plan.TotalFiles} hard links, {processedGB:F1} GB économisés)");
                        lastProgressUpdate = DateTime.UtcNow;
                    }
                }
                else
                {
                    Console.WriteLine($"❌ Échec de création du hard link pour {fileInfo.RelativePath}");
                    errorCount++;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Erreur lors de la création du hard link de {fileInfo.RelativePath} : {ex.Message}");
                errorCount++;
            }
        }

        // Résultats finaux
        Console.WriteLine($"✅ Création terminée : {successCount} hard links créés avec succès");
        if (errorCount > 0)
        {
            Console.WriteLine($"❌ Erreurs : {errorCount} hard links n'ont pas pu être créés");
        }

        var finalSize = processedSize / (1024.0 * 1024 * 1024);
        Console.WriteLine($"� Espace disque économisé : {finalSize:F2} GB");
        
        if (successCount > 0)
        {
            Console.WriteLine("🔗 Les fichiers sont maintenant liés et se synchroniseront automatiquement !");
        }

        return errorCount == 0;
    }
}

/// <summary>
/// Métadonnées enrichies d'un fichier pour l'analyse des uniques
/// </summary>
public class UniqueFileMetadata : FileMetadata
{
    public required string RelativePath { get; init; }
}

/// <summary>
/// Plan de création de hard links pour fichiers uniques
/// </summary>
public class LinkPlan
{
    public required string SourceDirectory { get; init; }
    public required string TargetDirectory { get; init; }
    public required List<LinkFileInfo> Files { get; init; }
    public int TotalFiles { get; set; }
    public long TotalSize { get; set; }
    public int DirectoriesToCreate { get; set; }
    public int FilesToOverwrite { get; set; }
}

/// <summary>
/// Informations sur un fichier pour lequel créer un hard link
/// </summary>
public class LinkFileInfo
{
    public required string SourcePath { get; init; }
    public required string TargetPath { get; init; }
    public required string TargetDirectory { get; init; }
    public required string RelativePath { get; init; }
    public required long Size { get; init; }
    public required DateTime LastModified { get; init; }
    public bool DirectoryExists { get; set; }
    public bool TargetFileExists { get; set; }
}
