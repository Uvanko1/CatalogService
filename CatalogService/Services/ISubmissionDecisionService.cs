using CatalogService.DTOs;
using CatalogService.Models;

namespace CatalogService.Services;

public interface ISubmissionDecisionService
{
    Task<SubmissionDecision?> GetByOperationIdAsync(Guid operationId);
    Task<SubmissionDecision> ApplyDecisionAsync(int submissionId, SubmissionDecisionDto submissionDecision);
}
