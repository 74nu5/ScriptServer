using HardlinkAnalyzer;
using HardlinkAnalyzer.Core;
// Vérifier les arguments
if (args.Length == 0)
{
    ShowUsage();
    return 1;
}

var command = args[0].ToLowerInvariant();

return command switch
{
    "analyze" or "analyse" => await HandleAnalyzeCommand(args),
    "analyze-fast" or "analyse-rapide" => await HandleAnalyzeFastCommand(args),
    "unique" or "uniques" => await HandleUniqueCommand(args),
    "copy-unique" or "copier-uniques" or "link-unique" or "lier-uniques" => await HandleCopyUniqueCommand(args),
    "apply" or "fix" => await HandleApplyCommand(),
    "verify" => await HandleVerifyCommand(args),
    "clean" or "cleanup" => HandleCleanupCommand(args),
    "cache-stats" or "stats-cache" => HandleCacheStatsCommand(args),
    _ => await HandleLegacyMode(args), // Mode legacy : si pas de commande, traiter comme analyse
};

static void ShowUsage()
{
    Console.WriteLine("🔍 HardlinkAnalyzer - Analyseur et correcteur de hard links optimisé");
    Console.WriteLine();
    Console.WriteLine("Usage:");
    Console.WriteLine("  HardlinkAnalyzer analyze <dossier_A> <dossier_B>      - Analyser et générer un plan");
    Console.WriteLine("  HardlinkAnalyzer analyze-fast <dossier_A> <dossier_B> - Analyse optimisée (gros fichiers)");
    Console.WriteLine("  HardlinkAnalyzer unique <dossier_A> <dossier_B>       - Analyser les fichiers uniques");
    Console.WriteLine("  HardlinkAnalyzer copy-unique <dossier_A> <dossier_B>  - Créer hard links des fichiers uniques de A vers B");
    Console.WriteLine("  HardlinkAnalyzer apply                                - Appliquer le plan de correction");
    Console.WriteLine("  HardlinkAnalyzer verify <fichier1> <fichier2>         - Vérifier si deux fichiers sont liés");
    Console.WriteLine("  HardlinkAnalyzer clean [répertoire]                   - Nettoyer les caches de hashes");
    Console.WriteLine("  HardlinkAnalyzer cache-stats [répertoire]             - Statistiques du cache");
    Console.WriteLine();
    Console.WriteLine("Options communes:");
    Console.WriteLine("  --exclude <extensions>     - Exclure des extensions de fichier (ex: .tmp,.log)");
    Console.WriteLine("  --exclude-dev              - Exclure les fichiers de développement (.git, node_modules, etc.)");
    Console.WriteLine("  --exclude-media            - Exclure les fichiers multimédia volumineux");
    Console.WriteLine("  --dry-run                  - Mode simulation (copy-unique seulement)");
    Console.WriteLine("  --auto-confirm             - Confirmation automatique (copy-unique seulement)");
    Console.WriteLine();
    Console.WriteLine("Mode legacy (rétrocompatibilité):");
    Console.WriteLine("  HardlinkAnalyzer <dossier_A> <dossier_B>              - Analyser (ancien mode)");
    Console.WriteLine();
    Console.WriteLine("💡 Optimisations pour gros fichiers (>100MB) :");
    Console.WriteLine("   • Hash rapide (premiers/derniers MB) pour pré-filtrage");
    Console.WriteLine("   • Cache persistant avec métadonnées optimisées");
    Console.WriteLine("   • Progression détaillée et parallélisme intelligent");
    Console.WriteLine();
    Console.WriteLine("🔍 Analyse des fichiers uniques :");
    Console.WriteLine("   • Détecte les fichiers présents uniquement dans A ou B");
    Console.WriteLine("   • Génère un rapport détaillé avec tailles et chemins");
    Console.WriteLine("   • Utile pour identifier les différences entre répertoires");
    Console.WriteLine();
    Console.WriteLine("📁 Création de hard links pour fichiers uniques :");
    Console.WriteLine("   • Crée des hard links des fichiers uniques de A vers B en conservant l'arborescence");
    Console.WriteLine("   • Économise l'espace disque (0 duplication) et synchronise automatiquement");
    Console.WriteLine("   • Supporte un mode simulation avec --dry-run");
    Console.WriteLine();
    Console.WriteLine("🚫 Filtrage des extensions :");
    Console.WriteLine("   • --exclude .tmp,.log      - Exclure des extensions spécifiques");
    Console.WriteLine("   • --exclude-dev            - Exclure .git, node_modules, bin, obj, .vs, etc.");
    Console.WriteLine("   • --exclude-media          - Exclure .mp4, .mkv, .avi, .mov, .mp3, etc.");
}

static (FileFilter filter, string[] remainingArgs) ParseArgsWithFilter(string[] args)
{
    var argsList = args.ToList();
    var filter = new FileFilter();
    
    // Chercher les options de filtrage
    for (int i = 0; i < argsList.Count; i++)
    {
        var arg = argsList[i].ToLowerInvariant();
        
        if (arg == "--exclude" && i + 1 < argsList.Count)
        {
            // Extensions personnalisées
            var extensions = argsList[i + 1];
            filter = FileFilter.FromString(extensions);
            argsList.RemoveAt(i + 1);
            argsList.RemoveAt(i);
            i--;
        }
        else if (arg == "--exclude-dev")
        {
            filter = FileFilter.CreateDeveloperFilter();
            argsList.RemoveAt(i);
            i--;
        }
        else if (arg == "--exclude-media")
        {
            filter = FileFilter.CreateMediaFilter();
            argsList.RemoveAt(i);
            i--;
        }
    }
    
    return (filter, argsList.ToArray());
}

static async Task<int> HandleAnalyzeCommand(string[] args)
{
    if (args.Length != 3)
    {
        Console.WriteLine("❌ Usage: HardlinkAnalyzer analyze <dossier_A> <dossier_B>");
        return 1;
    }

    var dirA = args[1];
    var dirB = args[2];

    if (!Directory.Exists(dirA) || !Directory.Exists(dirB))
    {
        Console.WriteLine("❌ L'un des répertoires spécifiés n'existe pas.");
        Console.WriteLine($"Répertoire A : {dirA} - {(Directory.Exists(dirA) ? "✅" : "❌")}");
        Console.WriteLine($"Répertoire B : {dirB} - {(Directory.Exists(dirB) ? "✅" : "❌")}");
        return 1;
    }

    var analyzer = new HardlinkAnalyzer.Core.HardlinkAnalyzer();
    await analyzer.AnalyzeAndGeneratePlanAsync(dirA, dirB);

    Console.WriteLine();
    Console.WriteLine("💡 Pour appliquer les corrections, utilisez : HardlinkAnalyzer apply");

    return 0;
}

static async Task<int> HandleAnalyzeFastCommand(string[] args)
{
    if (args.Length != 3)
    {
        Console.WriteLine("❌ Usage: HardlinkAnalyzer analyze-fast <dossier_A> <dossier_B>");
        return 1;
    }

    var dirA = args[1];
    var dirB = args[2];

    if (!Directory.Exists(dirA) || !Directory.Exists(dirB))
    {
        Console.WriteLine("❌ L'un des répertoires spécifiés n'existe pas.");
        Console.WriteLine($"Répertoire A : {dirA} - {(Directory.Exists(dirA) ? "✅" : "❌")}");
        Console.WriteLine($"Répertoire B : {dirB} - {(Directory.Exists(dirB) ? "✅" : "❌")}");
        return 1;
    }

    Console.WriteLine("⚡ Mode analyse rapide activé pour gros fichiers !");
    var analyzer = new OptimizedHardlinkAnalyzer();
    await analyzer.AnalyzeAndGeneratePlanAsync(dirA, dirB);

    Console.WriteLine();
    Console.WriteLine("💡 Pour appliquer les corrections, utilisez : HardlinkAnalyzer apply");

    return 0;
}

static async Task<int> HandleUniqueCommand(string[] args)
{
    var (filter, remainingArgs) = ParseArgsWithFilter(args);
    
    if (remainingArgs.Length != 3)
    {
        Console.WriteLine("❌ Usage: HardlinkAnalyzer unique <dossier_A> <dossier_B> [options]");
        return 1;
    }

    var dirA = remainingArgs[1];
    var dirB = remainingArgs[2];

    if (!Directory.Exists(dirA) || !Directory.Exists(dirB))
    {
        Console.WriteLine("❌ L'un des répertoires spécifiés n'existe pas.");
        Console.WriteLine($"Répertoire A : {dirA} - {(Directory.Exists(dirA) ? "✅" : "❌")}");
        Console.WriteLine($"Répertoire B : {dirB} - {(Directory.Exists(dirB) ? "✅" : "❌")}");
        return 1;
    }

    Console.WriteLine("🔍 Analyse spécialisée des fichiers uniques...");
    var analyzer = new UniqueFilesAnalyzer(".", filter);
    await analyzer.AnalyzeUniqueFilesAsync(dirA, dirB);

    Console.WriteLine();
    Console.WriteLine("💡 Consultez le fichier 'unique_files_report.txt' pour les détails complets");

    return 0;
}

static async Task<int> HandleApplyCommand()
{
    await HardlinkCorrector.ApplyHardlinkFixAsync();
    return 0;
}

static async Task<int> HandleVerifyCommand(string[] args)
{
    if (args.Length != 3)
    {
        Console.WriteLine("❌ Usage: HardlinkAnalyzer verify <fichier1> <fichier2>");
        return 1;
    }

    var file1 = args[1];
    var file2 = args[2];

    if (!File.Exists(file1) || !File.Exists(file2))
    {
        Console.WriteLine("❌ L'un des fichiers spécifiés n'existe pas.");
        Console.WriteLine($"Fichier 1 : {file1} - {(File.Exists(file1) ? "✅" : "❌")}");
        Console.WriteLine($"Fichier 2 : {file2} - {(File.Exists(file2) ? "✅" : "❌")}");
        return 1;
    }

    await Task.Run(() =>
    {
        var areLinked = HardlinkCorrector.AreHardLinked(file1, file2);

        if (areLinked)
        {
            Console.WriteLine($"🔗 Les fichiers sont liés par hard link :");
            Console.WriteLine($"   {Path.GetFileName(file1)} ↔ {Path.GetFileName(file2)}");
        }
        else
        {
            Console.WriteLine($"❌ Les fichiers ne sont PAS liés par hard link :");
            Console.WriteLine($"   {Path.GetFileName(file1)} ≠ {Path.GetFileName(file2)}");
        }
    });

    return 0;
}

static async Task<int> HandleLegacyMode(string[] args)
{
    if (args.Length != 2)
    {
        Console.WriteLine("❌ Utilisation : HardlinkAnalyzer.exe dossier_A dossier_B");
        Console.WriteLine("💡 Ou utilisez le nouveau mode : HardlinkAnalyzer analyze dossier_A dossier_B");
        return 1;
    }

    var dirA = args[0];
    var dirB = args[1];

    if (!Directory.Exists(dirA) || !Directory.Exists(dirB))
    {
        Console.WriteLine("❌ L'un des répertoires spécifiés n'existe pas.");
        Console.WriteLine($"Répertoire A : {dirA} - {(Directory.Exists(dirA) ? "✅" : "❌")}");
        Console.WriteLine($"Répertoire B : {dirB} - {(Directory.Exists(dirB) ? "✅" : "❌")}");
        return 1;
    }

    var analyzer = new HardlinkAnalyzer.Core.HardlinkAnalyzer();
    await analyzer.AnalyzeAndGeneratePlanAsync(dirA, dirB);

    Console.WriteLine();
    Console.WriteLine("💡 Pour appliquer les corrections, utilisez : HardlinkAnalyzer apply");

    return 0;
}

static int HandleCacheStatsCommand(string[] args)
{
    string targetDirectory = args.Length > 1 ? args[1] : ".";
    
    Console.WriteLine("📊 Statistiques du cache de hashes...");
    Console.WriteLine($"Répertoire cible : {Path.GetFullPath(targetDirectory)}");
    
    var cache = new FileHashCache(targetDirectory);
    cache.PrintCacheStats();
    
    return 0;
}

static int HandleCleanupCommand(string[] args)
{
    string targetDirectory = args.Length > 1 ? args[1] : ".";

    Console.WriteLine("🧹 Nettoyage des caches de hashes...");
    Console.WriteLine($"Répertoire cible : {Path.GetFullPath(targetDirectory)}");

    var cacheFile = Path.Combine(targetDirectory, ".hardlink_cache.json");
    int deletedFiles = 0;

    try
    {
        if (File.Exists(cacheFile))
        {
            var fileInfo = new FileInfo(cacheFile);
            Console.WriteLine($"🗑️  Suppression : {cacheFile} ({fileInfo.Length / 1024.0:F1} KB)");
            File.Delete(cacheFile);
            deletedFiles++;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"⚠️  Impossible de supprimer {cacheFile} : {ex.Message}");
    }

    if (deletedFiles > 0)
    {
        Console.WriteLine($"✅ {deletedFiles} fichier(s) de cache supprimé(s)");
    }
    else
    {
        Console.WriteLine("ℹ️  Aucun fichier de cache trouvé");
    }

    return 0;
}

// Gère la commande de copie des fichiers uniques
static async Task<int> HandleCopyUniqueCommand(string[] args)
{
    var argsList = args.ToList();
    var dryRun = false;
    var autoConfirm = false;
    
    // Parser les flags
    if (argsList.Contains("--dry-run"))
    {
        dryRun = true;
        argsList.Remove("--dry-run");
    }
    if (argsList.Contains("--yes"))
    {
        autoConfirm = true;
        argsList.Remove("--yes");
    }
    
    var (filter, remainingArgs) = ParseArgsWithFilter(argsList.ToArray());
    
    if (remainingArgs.Length < 3)
    {
        Console.WriteLine("❌ Usage: HardlinkAnalyzer copy-unique <dossier_A> <dossier_B> [options]");
        Console.WriteLine();
        Console.WriteLine("Options:");
        Console.WriteLine("  --dry-run       Simule la création de hard links sans effectuer les opérations réelles");
        Console.WriteLine("  --yes           Accepte automatiquement la création (pas de confirmation)");
        Console.WriteLine("  --exclude <ext> Exclure des extensions (ex: .tmp,.log)");
        Console.WriteLine("  --exclude-dev   Exclure les fichiers de développement");
        Console.WriteLine("  --exclude-media Exclure les fichiers multimédia volumineux");
        Console.WriteLine();
        Console.WriteLine("💡 Cette commande crée des hard links (pas des copies) pour économiser l'espace disque");
        return 1;
    }

    var dirA = remainingArgs[1];
    var dirB = remainingArgs[2];

    if (!Directory.Exists(dirA))
    {
        Console.WriteLine($"❌ Le répertoire source '{dirA}' n'existe pas");
        return 1;
    }

    if (!Directory.Exists(dirB))
    {
        Console.WriteLine($"❌ Le répertoire de destination '{dirB}' n'existe pas");
        return 1;
    }

    try
    {
        var analyzer = new UniqueFilesAnalyzer(".", filter);
        var success = await analyzer.LinkUniqueFilesFromAToB(dirA, dirB, dryRun, autoConfirm);
        return success ? 0 : 1;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ Erreur : {ex.Message}");
        Console.WriteLine($"   {ex.StackTrace}");
        return 1;
    }
}

