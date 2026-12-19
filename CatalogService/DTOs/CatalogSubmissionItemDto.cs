namespace CatalogService.DTOs;
using Microsoft.AspNetCore.Mvc;

public class CatalogSubmissionItemDto
{
    [FromForm(Name = "id")]
    public int Id { get; set; }
    [FromForm(Name = "title")]
    public string Title { get; set; } = string.Empty;
    [FromForm(Name = "description")]
    public string? Description { get; set; }
    [FromForm(Name = "category_id")]
    public int? CategoryId { get; set; }
    [FromForm(Name = "proposed_category_name")]
    public string? ProposedCategoryName { get; set; }
    [FromForm(Name = "status")]
    public string Status { get; set; } = string.Empty;
    [FromForm(Name = "created_at")]
    public DateTime CreatedAt { get; set; }
    [FromForm(Name = "image_url")]
    public string? ImageUrl { get; set; }
    [FromForm(Name = "result_object_id")]
    public int? ResultObjectId { get; set; }
    [FromForm(Name = "rejection_reason")]
    public string? RejectionReason { get; set; }
}