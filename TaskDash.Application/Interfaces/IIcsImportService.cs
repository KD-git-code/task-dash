using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TaskDash.Application.Interfaces;

public sealed class IcsPreviewResult
{
    public int EventCount { get; set; }
    public List<string> SampleTitles { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

public sealed class IcsImportResult
{
    public int ImportedCount { get; set; }
    public int SkippedCount { get; set; }
    public string Message { get; set; } = string.Empty;
}

public interface IIcsImportService
{
    Task<IcsPreviewResult> PreviewAsync(string filePath);
    Task<IcsImportResult> ImportAsync(string filePath, Guid? categoryId = null);
}
