using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WinCarePro.Core.Helpers;

/// <summary>
/// Enterprise-grade security guard for filesystem operations.
/// Prevents Path Traversal vulnerabilities, symlink/reparse-point exploits,
/// and accidental deletion of Windows critical system files and directories.
/// </summary>
public static class SafePathGuard
{
    private static readonly HashSet<string> BlacklistedExactPaths = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<string> BlacklistedPathPrefixes = new();
    private static readonly List<string> AllowedExceptionPrefixes = new();
    private static readonly HashSet<string> ProtectedSensitiveFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "pagefile.sys", "hiberfil.sys", "swapfile.sys", "NTUSER.DAT",
        "SAM", "SYSTEM", "SECURITY", "SOFTWARE", "DEFAULT",
        "BCD", "BOOTSECT.BAK", "BitLocker.tpm",
        "Login Data", "Login Data For Account", "Web Data", "Local State",
        "Cookies", "Cookies-journal", "key4.db", "logins.json", "cert9.db",
        "Vault.dat", "credentials", "id_rsa", "id_ed25519", "id_ecdsa", "id_dsa", "known_hosts",
        "token.json", "client_secret.json", "azureProfile.json", ".env", "private_key.pem", "keepass.kdbx",
        "wallet.dat", "kubeconfig", ".npmrc", ".pypirc", ".netrc", "secring.gpg", "pubring.kbx"
    };

    static SafePathGuard()
    {
        InitializeBlacklist();
    }

    /// <summary>
    /// Canonicalizes a path and strips redundant trailing directory separators, preserving root drive format.
    /// </summary>
    public static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string fullPath = Path.GetFullPath(path);
        string? root = Path.GetPathRoot(fullPath);
        if (!string.IsNullOrEmpty(root) && string.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase))
        {
            return fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }

        return fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    /// <summary>
    /// Checks whether candidatePath is equal to or a genuine subdirectory/subfile of basePath.
    /// Uses boundary-aware comparison so "C:\Windows\System32_backup" is NOT considered part of "C:\Windows\System32".
    /// </summary>
    public static bool IsSameOrChildPath(string basePath, string candidatePath)
    {
        if (string.IsNullOrWhiteSpace(basePath) || string.IsNullOrWhiteSpace(candidatePath))
            return false;

        string normBase = NormalizePath(basePath);
        string normCandidate = NormalizePath(candidatePath);

        if (string.Equals(normBase, normCandidate, StringComparison.OrdinalIgnoreCase))
            return true;

        string baseWithSep = normBase.EndsWith(Path.DirectorySeparatorChar)
            ? normBase
            : normBase + Path.DirectorySeparatorChar;

        return normCandidate.StartsWith(baseWithSep, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks whether the specified path is inside an allowed maintenance zone (Windows Temp, Windows Logs, SoftwareDistribution\Download).
    /// </summary>
    public static bool IsAllowedExceptionPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        string norm = NormalizePath(path);
        foreach (var allowed in AllowedExceptionPrefixes)
        {
            if (string.Equals(allowed, norm, StringComparison.OrdinalIgnoreCase))
            {
                // Never allow deleting the root container of critical maintenance directories itself
                if (allowed.EndsWith("Temp", StringComparison.OrdinalIgnoreCase) ||
                    allowed.EndsWith("Logs", StringComparison.OrdinalIgnoreCase) ||
                    allowed.EndsWith("Download", StringComparison.OrdinalIgnoreCase) ||
                    allowed.EndsWith("Minidump", StringComparison.OrdinalIgnoreCase) ||
                    allowed.EndsWith("Prefetch", StringComparison.OrdinalIgnoreCase) ||
                    allowed.EndsWith("DeliveryOptimization", StringComparison.OrdinalIgnoreCase) ||
                    allowed.EndsWith("LogFiles", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
                return true;
            }

            if (IsSameOrChildPath(allowed, norm))
                return true;
        }
        return false;
    }

    private static void InitializeBlacklist()
    {
        try
        {
            // System root & core drives
            var systemDrive = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            BlacklistedExactPaths.Add(NormalizePath(systemDrive));

            var winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrEmpty(winDir))
            {
                BlacklistedExactPaths.Add(NormalizePath(winDir));
                BlacklistedExactPaths.Add(NormalizePath(Path.Combine(winDir, "System32")));
                BlacklistedExactPaths.Add(NormalizePath(Path.Combine(winDir, "SysWOW64")));
                BlacklistedExactPaths.Add(NormalizePath(Path.Combine(winDir, "WinSxS")));
                BlacklistedExactPaths.Add(NormalizePath(Path.Combine(winDir, "system.ini")));
                BlacklistedExactPaths.Add(NormalizePath(Path.Combine(winDir, "win.ini")));

                // Prefix protections: Protect Windows directory and all critical subdirectories
                BlacklistedPathPrefixes.Add(NormalizePath(winDir));
                BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(winDir, "System32")));
                BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(winDir, "SysWOW64")));
                BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(winDir, "WinSxS")));
                BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(winDir, "Boot")));
                BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(winDir, @"system32\config")));

                AllowedExceptionPrefixes.Add(NormalizePath(Path.Combine(winDir, "Temp")));
                AllowedExceptionPrefixes.Add(NormalizePath(Path.Combine(winDir, "Logs")));
                AllowedExceptionPrefixes.Add(NormalizePath(Path.Combine(winDir, "Minidump")));
                AllowedExceptionPrefixes.Add(NormalizePath(Path.Combine(winDir, "MEMORY.DMP")));
                AllowedExceptionPrefixes.Add(NormalizePath(Path.Combine(winDir, "Prefetch")));
                AllowedExceptionPrefixes.Add(NormalizePath(Path.Combine(winDir, @"SoftwareDistribution\Download")));
                AllowedExceptionPrefixes.Add(NormalizePath(Path.Combine(winDir, @"SoftwareDistribution\DeliveryOptimization")));
                AllowedExceptionPrefixes.Add(NormalizePath(Path.Combine(winDir, "SoftwareDistribution.old")));
                AllowedExceptionPrefixes.Add(NormalizePath(Path.Combine(winDir, @"System32\catroot2.old")));
                AllowedExceptionPrefixes.Add(NormalizePath(Path.Combine(winDir, @"System32\LogFiles")));
            }

            // System Drive root critical boot components
            BlacklistedExactPaths.Add(NormalizePath(Path.Combine(systemDrive, "bootmgr")));
            BlacklistedExactPaths.Add(NormalizePath(Path.Combine(systemDrive, "BOOTNXT")));
            BlacklistedExactPaths.Add(NormalizePath(Path.Combine(systemDrive, "autoexec.bat")));
            BlacklistedExactPaths.Add(NormalizePath(Path.Combine(systemDrive, "config.sys")));
            BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(systemDrive, "Boot")));
            BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(systemDrive, "Recovery")));
            BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(systemDrive, "System Volume Information")));

            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrEmpty(programFiles))
            {
                BlacklistedExactPaths.Add(NormalizePath(programFiles));
                BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(programFiles, "Windows Defender")));
                BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(programFiles, "Windows Defender Advanced Threat Protection")));
            }

            var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(programFilesX86))
            {
                BlacklistedExactPaths.Add(NormalizePath(programFilesX86));
                BlacklistedPathPrefixes.Add(NormalizePath(Path.Combine(programFilesX86, "Windows Defender")));
            }

            var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            if (!string.IsNullOrEmpty(programData))
            {
                BlacklistedExactPaths.Add(NormalizePath(programData));
            }

            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(userProfile))
            {
                // Protect user profile root itself (e.g. C:\Users\Admin)
                BlacklistedExactPaths.Add(NormalizePath(userProfile));
                var usersDir = Directory.GetParent(userProfile)?.FullName;
                if (!string.IsNullOrEmpty(usersDir))
                {
                    BlacklistedExactPaths.Add(NormalizePath(usersDir));
                }
            }

            // Protect user personal documents & library directories
            var personalFolders = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
                Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                Environment.GetFolderPath(Environment.SpecialFolder.Favorites)
            };

            foreach (var folder in personalFolders)
            {
                if (!string.IsNullOrEmpty(folder))
                {
                    BlacklistedExactPaths.Add(NormalizePath(folder));
                    BlacklistedPathPrefixes.Add(NormalizePath(folder));
                }
            }
        }
        catch
        {
            // Fallback safety defaults
            BlacklistedExactPaths.Add(NormalizePath("C:\\"));
            BlacklistedExactPaths.Add(NormalizePath("C:\\Windows"));
            BlacklistedExactPaths.Add(NormalizePath("C:\\Windows\\System32"));
        }
    }

    /// <summary>
    /// Validates if a file or directory path is safe to delete or modify.
    /// Returns false if the path contains traversal tricks, points to Windows core files,
    /// or targets a reparse point (junction/symlink) that could cause unintended deletions.
    /// </summary>
    public static bool IsPathSafeForDeletion(string rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return false;

        // Check for null bytes or illegal characters
        if (rawPath.IndexOf('\0') >= 0 || rawPath.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            return false;

        // Check for basic traversal sequence
        if (rawPath.Contains(".."))
            return false;

        string trimmedRaw = rawPath.Trim();
        // Disallow bare drive letter references (e.g. "C:", "D:")
        if (trimmedRaw.Length == 2 && char.IsLetter(trimmedRaw[0]) && trimmedRaw[1] == ':')
            return false;

        try
        {
            // Normalize to full canonical path
            string fullPath = NormalizePath(rawPath);
            if (string.IsNullOrEmpty(fullPath))
                return false;

            // Never allow root drive deletion (e.g., "C:\", "D:\", "\\server\share")
            string? root = Path.GetPathRoot(fullPath);
            if (!string.IsNullOrEmpty(root))
            {
                string rootTrimmed = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fullTrimmed = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(rootTrimmed, fullTrimmed, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Check exact blacklisted paths
            if (BlacklistedExactPaths.Contains(fullPath))
                return false;

            // Check critical protected system prefixes using boundary-aware check
            foreach (var prefix in BlacklistedPathPrefixes)
            {
                if (IsSameOrChildPath(prefix, fullPath))
                {
                    // Exceptions: Specific maintenance subfolders (Temp, Logs, SoftwareDistribution\Download)
                    if (IsAllowedExceptionPath(fullPath))
                    {
                        break; // Allowed to continue to sensitive name and reparse checks
                    }

                    return false;
                }
            }

            // Check if file is critical system or credential store file
            string fileName = Path.GetFileName(fullPath);
            if (!string.IsNullOrEmpty(fileName) && ProtectedSensitiveFileNames.Contains(fileName))
            {
                return false;
            }

            // Check for symlinks / junction reparse points to prevent following links to sensitive folders.
            // Both files and directories possessing FileAttributes.ReparsePoint MUST be rejected.
            // Check link targets directly (handles broken / dangling symlinks whose targets do not exist)
            try
            {
                if (File.ResolveLinkTarget(fullPath, returnFinalTarget: false) != null ||
                    Directory.ResolveLinkTarget(fullPath, returnFinalTarget: false) != null)
                {
                    return false;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                // Reparse point resolution is best-effort on protected or non-existent paths
            }

            try
            {
                var attr = File.GetAttributes(fullPath);
                if ((attr & FileAttributes.ReparsePoint) != 0)
                {
                    return false;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                // Attribute lookup may fail for transient or access-denied paths; continue deeper checks
            }

            if (File.Exists(fullPath))
            {
                var fileInfo = new FileInfo(fullPath);
                if ((fileInfo.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    return false;
                }
            }
            else if (Directory.Exists(fullPath))
            {
                var dirInfo = new DirectoryInfo(fullPath);
                if ((dirInfo.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    return false;
                }

                // Directory depth validation: Prohibit deleting root or shallow directories (depth < 3)
                // e.g. C:\Windows, C:\Program Files, C:\ProgramData, C:\Users
                string[] segments = fullPath.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
                if (segments.Length < 3)
                {
                    return false;
                }

                // Explicitly protect C:\Users\<Username> user profile roots
                if (segments.Length == 3 && segments[1].Equals("Users", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Validates if a directory itself is safe to delete.
    /// Strictly requires directory depth >= 3 and forbids Windows root, Program Files, ProgramData, and Users profile trees.
    /// </summary>
    public static bool IsSafeToDeleteDirectory(string dirPath)
    {
        if (string.IsNullOrWhiteSpace(dirPath)) return false;
        string norm = NormalizePath(dirPath);
        if (string.IsNullOrEmpty(norm)) return false;

        string[] segments = norm.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 3) return false;
        if (segments.Length == 3 && segments[1].Equals("Users", StringComparison.OrdinalIgnoreCase)) return false;

        return IsPathSafeForDeletion(norm);
    }

    /// <summary>
    /// Standard alias for IsPathSafeForDeletion adhering to Rules 02, 03, 07 and system specifications.
    /// Returns true if the path is safe to delete.
    /// </summary>
    public static bool IsSafeToDelete(string path) => IsPathSafeForDeletion(path);

    /// <summary>
    /// Validates if a directory container is safe to clean its internal contents.
    /// Allows maintenance directories (e.g. Temp, Prefetch, Minidump, SoftwareDistribution)
    /// and user cache directories to have their files cleaned, while strictly blocking
    /// root drives, Windows core directories, personal documents, and junction/symlink reparse points.
    /// </summary>
    public static bool IsSafeToCleanDirectory(string rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return false;

        if (rawPath.Contains(".."))
            return false;

        string trimmedRaw = rawPath.Trim();
        if (trimmedRaw.Length == 2 && char.IsLetter(trimmedRaw[0]) && trimmedRaw[1] == ':')
            return false;

        try
        {
            string fullPath = NormalizePath(rawPath);
            if (string.IsNullOrEmpty(fullPath))
                return false;

            // Never allow root drive content wiping (e.g., "C:\", "D:\")
            string? root = Path.GetPathRoot(fullPath);
            if (!string.IsNullOrEmpty(root))
            {
                string rootTrimmed = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fullTrimmed = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(rootTrimmed, fullTrimmed, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Check exact blacklisted paths (e.g. C:\Windows, C:\Windows\System32, C:\Program Files, C:\Users\Admin)
            if (BlacklistedExactPaths.Contains(fullPath))
                return false;

            // Check if within blacklisted system prefix (e.g., C:\Windows, Personal Folders)
            foreach (var prefix in BlacklistedPathPrefixes)
            {
                if (IsSameOrChildPath(prefix, fullPath))
                {
                    // Only allowed if fullPath is one of the allowed maintenance containers or inside one
                    bool isAllowedMaintenance = false;
                    foreach (var allowed in AllowedExceptionPrefixes)
                    {
                        if (IsSameOrChildPath(allowed, fullPath))
                        {
                            isAllowedMaintenance = true;
                            break;
                        }
                    }

                    if (!isAllowedMaintenance)
                        return false;

                    break;
                }
            }

            // Must NOT be a reparse point (junction / symlink)
            try
            {
                if (File.ResolveLinkTarget(fullPath, returnFinalTarget: false) != null ||
                    Directory.ResolveLinkTarget(fullPath, returnFinalTarget: false) != null)
                {
                    return false;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                // Link target inspection is best-effort
            }

            try
            {
                if (Directory.Exists(fullPath))
                {
                    var dirInfo = new DirectoryInfo(fullPath);
                    if ((dirInfo.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        return false;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                // Directory attribute probe is best-effort
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Safely deletes a file after verifying security constraints.
    /// </summary>
    public static bool TrySafeDeleteFile(string filePath)
    {
        if (!IsPathSafeForDeletion(filePath))
            return false;

        try
        {
            if (File.Exists(filePath))
            {
                File.SetAttributes(filePath, FileAttributes.Normal);
                File.Delete(filePath);
                return true;
            }
        }
        catch
        {
            return false;
        }

        return false;
    }

    /// <summary>
    /// Safely cleans files and subdirectories in a directory with full boundary checks,
    /// level-by-level traversal, reparse point rejection, and accurate accounting.
    /// </summary>
    public static (long deletedBytes, int filesDeleted) SafeCleanDirectoryWithStats(string dirPath, bool recursive = true)
    {
        if (string.IsNullOrWhiteSpace(dirPath) || !Directory.Exists(dirPath))
            return (0, 0);

        long deletedBytes = 0;
        int filesDeleted = 0;

        try
        {
            var dirInfo = new DirectoryInfo(dirPath);
            if ((dirInfo.Attributes & FileAttributes.ReparsePoint) != 0)
                return (0, 0); // Never enter reparse points

            foreach (var file in dirInfo.EnumerateFiles("*", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    if (IsPathSafeForDeletion(file.FullName))
                    {
                        long size = file.Length;
                        if (file.IsReadOnly)
                        {
                            file.Attributes = FileAttributes.Normal;
                        }
                        file.Delete();
                        deletedBytes += size;
                        filesDeleted++;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // File locked or protected — safely skip without aborting directory sweep
                }
            }

            if (recursive)
            {
                foreach (var subDir in dirInfo.EnumerateDirectories("*", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        if ((subDir.Attributes & FileAttributes.ReparsePoint) == 0 && IsSafeToDeleteDirectory(subDir.FullName))
                        {
                            var (subBytes, subFiles) = SafeCleanDirectoryWithStats(subDir.FullName, true);
                            deletedBytes += subBytes;
                            filesDeleted += subFiles;
                            try
                            {
                                subDir.Delete(false); // Only delete if empty
                            }
                            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                            {
                                // Subdirectory still contains locked items or is in use
                            }
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // Subdirectory access denied or removed concurrently
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("SafePathGuard.SafeCleanDirectoryWithStats", ex);
        }

        return (deletedBytes, filesDeleted);
    }

    /// <summary>
    /// Safely cleans files in a directory without deleting the directory itself or violating safety rules.
    /// </summary>
    public static long SafeCleanDirectoryContents(string dirPath, bool recursive = true)
    {
        return SafeCleanDirectoryWithStats(dirPath, recursive).deletedBytes;
    }

    /// <summary>
    /// Pre-flight guard for file write operations: blocks path traversal, system/protected directories,
    /// Reparse Points, oversized payloads, and insufficient disk space.
    /// </summary>
    public static Models.OperationResult CanWriteFile(string rawPath, long maxBytes = 100L * 1024 * 1024, long? requiredBytes = null)
    {
        if (string.IsNullOrWhiteSpace(rawPath) || rawPath.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        {
            return Models.OperationResult.FailCode(Models.ErrorCodes.ValidationInvalidInput, "Target file path is null or contains invalid characters.");
        }

        if (rawPath.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return Models.OperationResult.FailCode(Models.ErrorCodes.IoPathBlocked, "UNC network paths are blocked for local file writes.");
        }

        if (requiredBytes.HasValue && (requiredBytes.Value < 0 || requiredBytes.Value > maxBytes))
        {
            return Models.OperationResult.FailCode(Models.ErrorCodes.ValidationInvalidInput, $"Requested write size ({requiredBytes.Value} bytes) exceeds limit ({maxBytes} bytes).");
        }

        string normalized;
        try
        {
            normalized = Path.GetFullPath(rawPath);
        }
        catch (Exception ex)
        {
            return Models.OperationResult.FailCode(Models.ErrorCodes.ValidationInvalidInput, ex.Message, ex);
        }

        if (!IsPathSafeForDeletion(normalized))
        {
            return Models.OperationResult.FailCode(Models.ErrorCodes.IoPathBlocked, $"Target path '{normalized}' is protected against modification.");
        }

        try
        {
            if (File.Exists(normalized))
            {
                var attrs = File.GetAttributes(normalized);
                if (attrs.HasFlag(FileAttributes.ReparsePoint))
                {
                    return Models.OperationResult.FailCode(Models.ErrorCodes.IoPathBlocked, "Target file is a Reparse Point / Symlink.");
                }
                if (attrs.HasFlag(FileAttributes.ReadOnly))
                {
                    return Models.OperationResult.FailCode(Models.ErrorCodes.IoFileLocked, "Target file is marked ReadOnly.");
                }
            }

            string? parentDir = Path.GetDirectoryName(normalized);
            if (!string.IsNullOrEmpty(parentDir) && Directory.Exists(parentDir))
            {
                var dirAttrs = File.GetAttributes(parentDir);
                if (dirAttrs.HasFlag(FileAttributes.ReparsePoint))
                {
                    return Models.OperationResult.FailCode(Models.ErrorCodes.IoPathBlocked, "Target parent directory is a Reparse Point / Symlink.");
                }
            }

            if (requiredBytes.HasValue && requiredBytes.Value > 0)
            {
                string? root = Path.GetPathRoot(normalized);
                if (!string.IsNullOrEmpty(root))
                {
                    var drive = new DriveInfo(root);
                    if (drive.IsReady && drive.AvailableFreeSpace < requiredBytes.Value)
                    {
                        return Models.OperationResult.FailCode(Models.ErrorCodes.IoDiskFull, $"Insufficient free space on {root}.");
                    }
                }
            }

            return Models.OperationResult.Ok();
        }
        catch (UnauthorizedAccessException ex)
        {
            return Models.OperationResult.FailCode(Models.ErrorCodes.OsPermElevationRequired, ex.Message, ex);
        }
        catch (IOException ex)
        {
            return Models.OperationResult.FailCode(Models.ErrorCodes.IoFileLocked, ex.Message, ex);
        }
    }
}
