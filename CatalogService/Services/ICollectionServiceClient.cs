namespace CatalogService.Services;
using CatalogService.DTOs;

public interface ICollectionServiceClient
{
    Task<GetRatingSummariesResponseDto> GetRatingSummariesAsync(
        GetRatingSummariesRequestDto requestDto);
}
