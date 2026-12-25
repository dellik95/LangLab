using Microsoft.AspNetCore.Http;

namespace LangLab.BuildingBlocks.Presentation.Http;

public sealed record MultipartUpload(IFormFile File, IFormCollection Fields)
{
    public static async Task<(MultipartUpload? Upload, string? Error)> ReadAsync(
        HttpRequest request,
        bool isMedia,
        long? maxFileSizeBytes,
        CancellationToken ct)
    {
        if (!request.HasFormContentType)
            return (null, isMedia ? "Multipart form data with 'file' field is required." : "Expected multipart/form-data with a 'file' field.");
        var fields = await request.ReadFormAsync(ct);
        var file = fields.Files.GetFile("file") ?? fields.Files.FirstOrDefault();
        if (file is null || file.Length == 0)
            return (null, isMedia ? "A non-empty file is required." : "Please attach a non-empty source file (.pptx, .docx, .pdf, .md, .txt).");
        if (maxFileSizeBytes.HasValue && file.Length > maxFileSizeBytes.Value)
            return (null, "File exceeds maximum 10 MB limit.");
        return (new(file, fields), null);
    }
}
