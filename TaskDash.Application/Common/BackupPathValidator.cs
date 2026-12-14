using System;
using System.IO;

namespace TaskDash.Application.Common;

/// <summary>
/// Validator for backup folders and export file paths.
/// </summary>
public static class BackupPathValidator
{
    /// <summary>
    /// Validates a backup folder path: rejects null/whitespace, relative paths, system directories,
    /// and verifies that the directory can be created and is writable.
    /// </summary>
    public static Result ValidateBackupFolder(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return Result.Fail("Folder path cannot be null or whitespace.");
        }

        if (!Path.IsPathRooted(folderPath))
        {
            return Result.Fail("Folder path must be an absolute rooted path.");
        }

        try
        {
            // Normalize path
            var fullPath = Path.GetFullPath(folderPath);

            // Check system / protected directories
            if (IsProtectedDirectory(fullPath))
            {
                return Result.Fail("Backup folder cannot be located within Windows, Program Files, or application base directories.");
            }

            // Verify directory can be created / exists, and is writable
            Directory.CreateDirectory(fullPath);

            // Probe write test
            var probeFile = Path.Combine(fullPath, ".taskdash-write-test");
            File.WriteAllText(probeFile, "test");
            if (File.Exists(probeFile))
            {
                File.Delete(probeFile);
            }

            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail($"Backup folder validation failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Validates an export file path: rejects null/whitespace, non-rooted paths, dangerous extensions,
    /// parent folders inside system directories, and ensures the extension matches the expected extension.
    /// </summary>
    public static Result ValidateExportFilePath(string? filePath, string expectedExtension)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return Result.Fail("File path cannot be null or whitespace.");
        }

        if (!Path.IsPathRooted(filePath))
        {
            return Result.Fail("File path must be an absolute rooted path.");
        }

        if (string.IsNullOrWhiteSpace(expectedExtension))
        {
            return Result.Fail("Expected extension must be specified.");
        }

        try
        {
            var fullPath = Path.GetFullPath(filePath);
            var extension = Path.GetExtension(fullPath);

            // Normalize expected extension to start with '.'
            if (!expectedExtension.StartsWith('.'))
            {
                expectedExtension = "." + expectedExtension;
            }

            // Check extension match (case-insensitive)
            if (!string.Equals(extension, expectedExtension, StringComparison.OrdinalIgnoreCase))
            {
                return Result.Fail($"File extension must be '{expectedExtension}'.");
            }

            // Check dangerous or system extensions
            if (IsDangerousExportExtension(extension))
            {
                return Result.Fail($"Export file extension '{extension}' is not allowed.");
            }

            // Check parent directory against protected paths
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory) && IsProtectedDirectory(directory))
            {
                return Result.Fail("Export file location cannot be inside Windows, Program Files, or application base directories.");
            }

            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail($"Export file path validation failed: {ex.Message}");
        }
    }

    private static bool IsProtectedDirectory(string path)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);

            // Check Windows directory
            var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrEmpty(windowsDir) && IsSubPathOf(fullPath, windowsDir))
            {
                return true;
            }

            // Check Program Files
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrEmpty(programFiles) && IsSubPathOf(fullPath, programFiles))
            {
                return true;
            }

            // Check Program Files (x86)
            var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(programFilesX86) && IsSubPathOf(fullPath, programFilesX86))
            {
                return true;
            }

            // Check AppContext.BaseDirectory
            var baseDir = AppContext.BaseDirectory;
            if (!string.IsNullOrEmpty(baseDir) && IsSubPathOf(fullPath, baseDir))
            {
                return true;
            }

            return false;
        }
        catch
        {
            return true; // Conservative fallback if path checking fails
        }
    }

    private static bool IsDangerousExportExtension(string extension)
    {
        return extension.Equals(".db", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".dll", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".bat", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".ps1", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSubPathOf(string candidatePath, string parentPath)
    {
        var candidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidatePath));
        var parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parentPath));
        if (string.Equals(candidate, parent, StringComparison.OrdinalIgnoreCase))
            return true;
        return candidate.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
