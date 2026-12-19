namespace CatalogService.DTOs;

public class ResolveCatalogObjectsResponseDto
{
    public List<ResolvedCatalogObjectDto> Items { get; set; } = 
        new List<ResolvedCatalogObjectDto>();
    public List<int> NotFoundIds { get; set; } = new List<int>();
}
