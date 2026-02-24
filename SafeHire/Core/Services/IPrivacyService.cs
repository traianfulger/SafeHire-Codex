using SafeHire.Core.Models;

namespace SafeHire.Core.Services;

public interface IPrivacyService
{
    Task<MaskedDocument> RedactCandidateAsync(InputDocument source, int candidateIndex, CancellationToken cancellationToken = default);
    CandidateInfo? ResolveCandidate(Guid candidateId);
}
