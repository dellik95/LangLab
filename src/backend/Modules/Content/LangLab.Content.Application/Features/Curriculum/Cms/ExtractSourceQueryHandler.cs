using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class ExtractSourceQueryHandler(ISourceDocumentExtractorRegistry extractorRegistry)
{
    public async Task<Outcome<ExtractSourceResponseDto>> HandleAsync(
        byte[] bytes,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var extracted = await extractorRegistry.ExtractAsync(bytes, fileName, cancellationToken);
            return new ExtractSourceResponseDto(
                extracted.FileName,
                extracted.SourceFormat,
                extracted.UnitCount,
                extracted.UnitLabel,
                extracted.ExtractedText,
                extracted.CharacterCount,
                extracted.WasTruncated,
                extracted.Warnings);
        }
        catch (InvalidOperationException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("file", ex.Message);
        }
    }
}
