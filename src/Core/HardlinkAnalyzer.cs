namespace HardlinkAnalyzer.Core;

/// <summary>
/// Analyseur de hard links entre deux répertoires
/// </summary>
public sealed class HardlinkAnalyzer
{
    private const string PlanFileName = "hardlink_fix_plan.txt";

    /// <summary>
    /// Analyse deux répertoires et génère un plan de correction des hard links
    /// </summary>
    /// <param name="dirA">Premier répertoire à analyser</param>
    /// <param name="dirB">Deuxième répertoire à analyser</param>
    public async Task AnalyzeAndGeneratePlanAsync(string dirA, string dirB)
    {
        Console.WriteLine("🔍 Génération du plan de correction des hard links...");
        Console.WriteLine($"Répertoire A : {dirA}");
        Console.WriteLine($"Répertoire B : {dirB}");
        Console.WriteLine($"Fichier de plan : {PlanFileName}");
        Console.WriteLine();

        // Effacer le fichier de plan existant
        if (File.Exists(PlanFileName))
        {
            File.Delete(PlanFileName);
        }

        try
        {
            // Étape 1 : collecter tous les inodes de B et leur chemin
            Console.WriteLine("📂 Collecte des informations sur le répertoire B...");
            var inodesB = await CollectInodesAsync(dirB);
            Console.WriteLine($"   Trouvé {inodesB.Count} fichiers dans le répertoire B");

            // Étape 2 : pré-calculer les hashes des fichiers de B pour optimisation (avec cache)
            Console.WriteLine("🔢 Pré-calcul des checksums du répertoire B...");
            var hashesToFilesB = await PrecomputeHashesWithCacheAsync(dirB);
            Console.WriteLine($"   Calculé {hashesToFilesB.Count} checksums uniques");

            // Étape 3 : chercher les fichiers de A sans lien vers B
            Console.WriteLine("🔎 Analyse des fichiers du répertoire A...");
            var filesA = Directory.GetFiles(dirA, "*", SearchOption.AllDirectories);
            
            // Créer le cache pour le répertoire A aussi
            var cacheA = new FileHashCache(Path.GetDirectoryName(Path.GetFullPath(dirA)) ?? dirA);
            
            var processedFiles = 0;
            var potentialLinks = 0;
            var noEquivalent = 0;

            await File.WriteAllTextAsync(PlanFileName, ""); // Créer le fichier vide

            foreach (var fileA in filesA)
            {
                processedFiles++;
                if (processedFiles % 100 == 0)
                {
                    Console.WriteLine($"   Traitement : {processedFiles}/{filesA.Length} fichiers...");
                }

                var inodeA = FileHelper.GetInode(fileA);
                
                // L'inode est-il présent dans B ?
                if (!inodesB.ContainsKey(inodeA))
                {
                    // Chercher un fichier dans B avec le même contenu (même checksum)
                    var hashA = await cacheA.GetHashAsync(fileA);
                    
                    // Utiliser le cache des hashes de B au lieu de recalculer
                    if (hashesToFilesB.TryGetValue(hashA, out var matchInB))
                    {
                        await File.AppendAllTextAsync(PlanFileName, $"{matchInB} {fileA}\n");
                        Console.WriteLine($"📎 Peut recréer hard link : {Path.GetFileName(fileA)} → {Path.GetFileName(matchInB)}");
                        potentialLinks++;
                    }
                    else
                    {
                        Console.WriteLine($"⚠️  Aucun équivalent trouvé dans B pour : {Path.GetFileName(fileA)}");
                        noEquivalent++;
                    }
                }
            }

            // Sauvegarder le cache A
            await cacheA.SaveCacheAsync();

            Console.WriteLine();
            Console.WriteLine($"✅ Plan de correction écrit dans : {PlanFileName}");
            Console.WriteLine($"📊 Résumé :");
            Console.WriteLine($"   • Fichiers traités : {processedFiles}");
            Console.WriteLine($"   • Hard links potentiels : {potentialLinks}");
            Console.WriteLine($"   • Fichiers sans équivalent : {noEquivalent}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Erreur lors de l'analyse : {ex.Message}");
            throw;
        }
    }

    /// <summary>
    /// Pré-calcule les hashes de tous les fichiers d'un répertoire avec cache persistant
    /// </summary>
    private async Task<Dictionary<string, string>> PrecomputeHashesWithCacheAsync(string directory)
    {
        var hashesToFiles = new Dictionary<string, string>();
        var files = Directory.GetFiles(directory, "*", SearchOption.AllDirectories);
        var cache = new FileHashCache(directory);

        // Nettoyer le cache des fichiers supprimés
        cache.CleanupCache();

        var processedFiles = 0;
        var cacheHits = 0;
        var cacheMisses = 0;

        foreach (var file in files)
        {
            try
            {
                processedFiles++;
                if (processedFiles % 50 == 0)
                {
                    Console.WriteLine($"     Calcul des hashes : {processedFiles}/{files.Length} (cache: {cacheHits} hits, {cacheMisses} miss)...");
                }

                var hash = await cache.GetHashAsync(file);
                
                // Compter les hits/miss du cache (approximation basée sur la rapidité)
                var startTime = DateTime.UtcNow;
                if ((DateTime.UtcNow - startTime).TotalMilliseconds < 1)
                {
                    cacheHits++;
                }
                else
                {
                    cacheMisses++;
                }

                // En cas de collision de hash (très rare), garder le premier fichier trouvé
                if (!hashesToFiles.ContainsKey(hash))
                {
                    hashesToFiles[hash] = file;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️  Erreur lors du calcul du hash de {file} : {ex.Message}");
                cacheMisses++;
            }
        }

        // Sauvegarder le cache
        await cache.SaveCacheAsync();
        cache.PrintCacheStats();

        Console.WriteLine($"📊 Statistiques de cache : {cacheHits} hits, {cacheMisses} miss ({cacheHits * 100.0 / (cacheHits + cacheMisses):F1}% hit rate)");

        return hashesToFiles;
    }

    /// <summary>
    /// Collecte tous les inodes d'un répertoire et leurs chemins
    /// </summary>
    private async Task<Dictionary<long, string>> CollectInodesAsync(string directory)
    {
        var inodes = new Dictionary<long, string>();
        var files = Directory.GetFiles(directory, "*", SearchOption.AllDirectories);

        await Task.Run(() =>
        {
            foreach (var file in files)
            {
                try
                {
                    var inode = FileHelper.GetInode(file);
                    inodes[inode] = file;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠️  Erreur lors de la lecture de {file} : {ex.Message}");
                }
            }
        });

        return inodes;
    }
}
