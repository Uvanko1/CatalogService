namespace CatalogService.DTOs;

public class GetRatingSummariesResponseDto
{
    public List<RatingSummaryItemDto> Items { get; set; } = new List<RatingSummaryItemDto>();
}
