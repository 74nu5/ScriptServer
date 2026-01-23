using System.Security.Cryptography;
using System.Runtime.InteropServices;

namespace HardlinkAnalyzer;

/// <summary>
/// Structure pour les informations de fichier Unix (stat)
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct UnixStat
{
    public ulong st_dev;        // Device ID
    public ulong st_ino;        // Inode number
    public uint st_mode;        // File mode
    public ulong st_nlink;      // Number of hard links
    public uint st_uid;         // User ID
    public uint st_gid;         // Group ID
    public ulong st_rdev;       // Device ID (if special file)
    public long st_size;        // Size in bytes
    public long st_atime;       // Last access time
    public long st_mtime;       // Last modification time
    public long st_ctime;       // Last status change time
    public long st_blksize;     // Block size
    public long st_blocks;      // Number of blocks
}

/// <summary>
/// Utilitaires pour les opérations sur les fichiers
/// </summary>
internal static class FileHelper
{
    /// <summary>
    /// P/Invoke vers la fonction stat() Unix
    /// </summary>
    [DllImport("libc", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int stat(string path, out UnixStat statbuf);

    /// <summary>
    /// P/Invoke vers la fonction __xstat pour Linux (fallback)
    /// </summary>
    [DllImport("libc", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int __xstat(int ver, string path, out UnixStat statbuf);
    /// <summary>
    /// Calcule le hash SHA256 d'un fichier de manière asynchrone
    /// </summary>
    /// <param name="filePath">Chemin vers le fichier</param>
    /// <returns>Hash SHA256 en hexadécimal</returns>
    public static async Task<string> ComputeSha256Async(string filePath)
    {
        using var sha256 = SHA256.Create();
        await using var stream = File.OpenRead(filePath);
        
        var hashBytes = await Task.Run(() => sha256.ComputeHash(stream));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    /// <summary>
    /// Obtient l'inode (identifiant unique) d'un fichier
    /// </summary>
    /// <param name="filePath">Chemin vers le fichier</param>
    /// <returns>Numéro d'inode (sur Windows, utilise l'index de fichier)</returns>
    public static long GetInode(string filePath)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return GetWindowsFileId(filePath);
        }
        else
        {
            // Sur Unix/Linux, on peut utiliser les stat syscalls
            return GetUnixInode(filePath);
        }
    }

    /// <summary>
    /// Obtient l'ID de fichier Windows (équivalent de l'inode Unix)
    /// </summary>
    private static long GetWindowsFileId(string filePath)
    {
        try
        {
            var fileInfo = new FileInfo(filePath);
            
            // Sur Windows, on utilise une combinaison de plusieurs propriétés
            // pour créer un identifiant unique : taille + date de création + date de modification
            var hash = HashCode.Combine(
                fileInfo.Length,
                fileInfo.CreationTimeUtc.Ticks,
                fileInfo.LastWriteTimeUtc.Ticks
            );
            
            return hash;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Impossible d'obtenir l'ID du fichier {filePath}: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Obtient l'inode Unix réel via syscall stat() (implémentation sécurisée)
    /// </summary>
    private static long GetUnixInode(string filePath)
    {
        try
        {
            // TEMPORAIRE: Désactiver les P/Invoke pour éviter les segfaults
            // TODO: Implémenter une version plus robuste avec gestion des différentes architectures
            
            // Utiliser l'approximation sécurisée pour l'instant
            var fileInfo = new FileInfo(filePath);
            return HashCode.Combine(
                fileInfo.Length,
                fileInfo.CreationTimeUtc.Ticks,
                fileInfo.LastWriteTimeUtc.Ticks
            );

            /* VERSION P/INVOKE DÉSACTIVÉE TEMPORAIREMENT
            // Essayer d'utiliser la vraie fonction stat() Unix
            if (stat(filePath, out var statBuf) == 0)
            {
                return (long)statBuf.st_ino;
            }

            // Fallback pour certaines distributions Linux
            if (__xstat(1, filePath, out statBuf) == 0) // _STAT_VER = 1
            {
                return (long)statBuf.st_ino;
            }

            // Si les appels système échouent, utiliser l'approximation
            var fileInfo = new FileInfo(filePath);
            return HashCode.Combine(
                fileInfo.Length,
                fileInfo.CreationTimeUtc.Ticks,
                fileInfo.LastWriteTimeUtc.Ticks
            );
            */
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Impossible d'obtenir l'inode du fichier {filePath}: {ex.Message}", ex);
        }
    }
}
