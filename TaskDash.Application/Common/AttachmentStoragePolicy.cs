using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TaskDash.Application.Common;

/// <summary>
/// Policy definitions and validation helpers for task file attachments.
/// </summary>
public static class AttachmentStoragePolicy
{
    /// <summary>
    /// Maximum allowed file size for a single task attachment (20 MB).
    /// </summary>
    public const long MaxFileSizeBytes = 20L * 1024 * 1024;

    /// <summary>
    /// Case-insensitive set of blocked file extensions that present security risks.
    /// </summary>
    public static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".com", ".msi", ".msp", ".ps1", ".psm1",
        ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".scr", ".pif",
        ".lnk", ".hta", ".cpl", ".reg", ".dll"
    };

    /// <summary>
    /// Gets the root directory for storing task attachments (%LOCALAPPDATA%\TaskDash\Attachments).
    /// </summary>
    public static string GetAttachmentRoot()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(localAppData))
        {
            localAppData = AppContext.BaseDirectory;
        }
        return Path.Combine(localAppData, "TaskDash", "Attachments");
    }

    /// <summary>
    /// Gets a safe storage path for an attachment: &lt;root&gt;\&lt;taskId:N&gt;\&lt;attachmentId:N&gt;.bin.
    /// Never uses the original filename on disk and never executes.
    /// </summary>
    public static string GetSafeStoragePath(Guid taskId, Guid attachmentId)
    {
        var root = GetAttachmentRoot();
        return Path.Combine(root, taskId.ToString("N"), $"{attachmentId:N}.bin");
    }

    /// <summary>
    /// Validates an attachment candidate based on filename, size, and extension policy.
    /// </summary>
    public static Result ValidateCandidate(string? originalFileName, long sizeBytes)
    {
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            return Result.Fail("Filename cannot be empty or whitespace.");
        }

        if (sizeBytes <= 0)
        {
            return Result.Fail("File size must be greater than zero.");
        }

        if (sizeBytes > MaxFileSizeBytes)
        {
            return Result.Fail($"File size exceeds the maximum allowed limit of {MaxFileSizeBytes / (1024 * 1024)} MB.");
        }

        var extension = Path.GetExtension(originalFileName);
        if (string.IsNullOrEmpty(extension) || BlockedExtensions.Contains(extension))
        {
            return Result.Fail($"File extension '{extension}' is not allowed or missing.");
        }

        return Result.Ok();
    }

    /// <summary>
    /// Sanitizes the original display filename: strips directory components, replaces invalid chars, and trims to 180 chars.
    /// </summary>
    public static string SanitizeDisplayName(string? originalFileName)
    {
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            return "unnamed_attachment";
        }

        // Strip directory components
        var fileName = Path.GetFileName(originalFileName);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "unnamed_attachment";
        }

        // Replace invalid filename characters with '_'
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitizedChars = fileName.Select(ch => invalidChars.Contains(ch) ? '_' : ch).ToArray();
        var sanitized = new string(sanitizedChars);

        // Trim whitespace and limit length to 180 characters
        sanitized = sanitized.Trim();
        if (sanitized.Length > 180)
        {
            var ext = Path.GetExtension(sanitized);
            var nameWithoutExt = Path.GetFileNameWithoutExtension(sanitized);
            
            int maxNameLength = 180 - ext.Length;
            if (maxNameLength > 0 && nameWithoutExt.Length > maxNameLength)
            {
                nameWithoutExt = nameWithoutExt.Substring(0, maxNameLength).TrimEnd();
            }
            
            sanitized = nameWithoutExt + ext;
        }

        return string.IsNullOrWhiteSpace(sanitized) ? "unnamed_attachment" : sanitized;
    }
}
