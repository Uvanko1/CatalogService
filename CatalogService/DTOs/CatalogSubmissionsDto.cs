using CatalogService.Models;
using Microsoft.AspNetCore.Mvc;

namespace CatalogService.DTOs;

public class CatalogSubmissionsDto
{
    [FromForm(Name = "items")]
    public List<CatalogSubmissionItemDto> Items { get; set; } = new();
}
