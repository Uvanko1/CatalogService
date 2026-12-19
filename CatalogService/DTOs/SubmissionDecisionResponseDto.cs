
using CatalogService.Models.Enums;

namespace CatalogService.DTOs;

public class SubmissionDecisionResponseDto
{
    public Guid OperationId { get; set; }
    public int SubmissionId { get; set; }
    public SubmissionDecisionAction Action { get; set; }
    public int? ResultObjectId { get; set; }
    public int? ResultCategoryId { get; set; }
    public DateTime CreatedAt { get; set; }
}
