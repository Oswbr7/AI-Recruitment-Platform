using BuildingBlocks.Application.Abstractions.Storage;
using CandidateService.Application.Features.Candidates.Common;
using CandidateService.Application.Features.Candidates.GetCandidates;
using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Candidates.UploadCv;

public sealed record UploadCvCommand(
    Guid CandidateId,
    string FileName,
    string ContentType,
    Stream Content
) : IRequest<CandidateResponse?>;

/// <summary>
/// Sube el CV del candidato al almacenamiento (Etapa 3,
/// docs/ai-roadmap.md). PDF o DOCX, máximo el límite de StorageOptions.
/// </summary>
public sealed class UploadCvHandler
    : IRequestHandler<UploadCvCommand, CandidateResponse?>
{
    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    };

    private readonly ICandidateRepository _candidates;
    private readonly IFileStorage _storage;
    private readonly IUnitOfWork _unitOfWork;

    public UploadCvHandler(
        ICandidateRepository candidates,
        IFileStorage storage,
        IUnitOfWork unitOfWork)
    {
        _candidates = candidates;
        _storage = storage;
        _unitOfWork = unitOfWork;
    }

    public async Task<CandidateResponse?> Handle(
        UploadCvCommand request,
        CancellationToken cancellationToken)
    {
        var candidate = await _candidates.GetByIdAsync(request.CandidateId, cancellationToken);

        if (candidate is null)
            return null;

        if (!AllowedContentTypes.Contains(request.ContentType))
            throw new InvalidOperationException(
                $"Formato no soportado: '{request.ContentType}'. Sube un PDF o un DOCX.");

        var storageKey = await _storage.SaveAsync(
            candidate.Id,
            request.FileName,
            request.Content,
            cancellationToken);

        candidate.AttachCv(request.FileName, request.ContentType, storageKey);

        await _candidates.UpdateAsync(candidate, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return candidate.ToResponse();
    }
}
