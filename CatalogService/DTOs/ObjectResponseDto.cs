namespace CatalogService.DTOs;

public class ObjectsResponseDto
{
    public List<ObjectPreviewDto> Items { get; set; } = new();
    public int? NextCursor { get; set; }
}