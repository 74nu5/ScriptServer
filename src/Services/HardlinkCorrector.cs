using System.Runtime.InteropServices;

namespace HardlinkAnalyzer;

/// <summary>
/// Applique les corrections de hard links basées sur un plan de correction
/// </summary>
public sealed partial class HardlinkCorrector
{
    private const string PlanFileName = "hardlink_fix_plan.txt";

    /// <summary>
    /// P/Invoke pour créer un hard link sur Windows
    /// </summary>
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkW(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);

    /// <summary>
    /// P/Invoke pour créer un hard link sur Unix/Linux  
    /// </summary>
    [DllImport("libc", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int link(string oldpath, string newpath);

    /// <summary>
    /// Applique le plan de correction des hard links
    /// </summary>
    public static async Task ApplyHardlinkFixAsync()
    {
        if (!File.Exists(PlanFileName))
        {
            Console.WriteLine($"❌ Fichier de plan {PlanFileName} introuvable");
            return;
        }

        Console.WriteLine("🔧 Application du plan de correction des hard links...");
        Console.WriteLine($"Lecture du fichier : {PlanFileName}");
        Console.WriteLine();

        try
        {
            var lines = await File.ReadAllLinesAsync(PlanFileName);
            
            if (lines.Length == 0)
            {
                Console.WriteLine("ℹ️  Le fichier de plan est vide, aucune correction à appliquer.");
                return;
            }

            var successCount = 0;
            var errorCount = 0;
            var missingSourceCount = 0;

            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var parts = line.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                
                if (parts.Length != 2)
                {
                    Console.WriteLine($"⚠️  Ligne invalide ignorée : {line}");
                    errorCount++;
                    continue;
                }

                var src = parts[0];
                var dst = parts[1];

                if (!File.Exists(src))
                {
                    Console.WriteLine($"⚠️  Source manquante : {src}");
                    missingSourceCount++;
                    continue;
                }

                try
                {
                    // Supprimer le fichier de destination s'il existe
                    if (File.Exists(dst))
                    {
                        File.Delete(dst);
                    }

                    // Créer le répertoire parent si nécessaire
                    var parentDir = Path.GetDirectoryName(dst);
                    if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
                    {
                        Directory.CreateDirectory(parentDir);
                    }

                    // Créer le hard link
                    var success = CreateHardLinkCrossPlatform(src, dst);
                    
                    if (success)
                    {
                        Console.WriteLine($"🔗 Hard link recréé : {Path.GetFileName(dst)} → {Path.GetFileName(src)}");
                        successCount++;
                    }
                    else
                    {
                        Console.WriteLine($"❌ Échec de création du hard link : {dst} → {src}");
                        errorCount++;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Erreur lors de la création du hard link {dst} → {src} : {ex.Message}");
                    errorCount++;
                }
            }

            Console.WriteLine();
            Console.WriteLine("✅ Application du plan terminée :");
            Console.WriteLine($"   • Hard links créés avec succès : {successCount}");
            Console.WriteLine($"   • Sources manquantes : {missingSourceCount}");
            Console.WriteLine($"   • Erreurs : {errorCount}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Erreur lors de la lecture du fichier de plan : {ex.Message}");
        }
    }

    /// <summary>
    /// Crée un hard link de manière cross-platform
    /// </summary>
    public static bool CreateHardLinkCrossPlatform(string existingFile, string newFile)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return CreateHardLinkW(newFile, existingFile, IntPtr.Zero);
        }
        else
        {
            // Sur Unix/Linux, utiliser la fonction link()
            return link(existingFile, newFile) == 0;
        }
    }

    /// <summary>
    /// Vérifie si deux fichiers sont liés par un hard link
    /// </summary>
    public static bool AreHardLinked(string file1, string file2)
    {
        try
        {
            if (!File.Exists(file1) || !File.Exists(file2))
                return false;

            var inode1 = FileHelper.GetInode(file1);
            var inode2 = FileHelper.GetInode(file2);

            return inode1 == inode2;
        }
        catch
        {
            return false;
        }
    }
}
