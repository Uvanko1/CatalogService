namespace CatalogService.Services;
using CatalogService.DTOs;
using CatalogService.Models.Enums;


public class CatalogQueryService
{
    private readonly CatalogStore _catalogStore;
    private readonly ObjectStorageService _objectStorageService;
    private readonly ICollectionServiceClient _collectionServiceClient;
    public CatalogQueryService(CatalogStore catalogStore,
        ObjectStorageService objectStorageService,
        ICollectionServiceClient collectionServiceClient)
    {
        _catalogStore = catalogStore;
        _objectStorageService = objectStorageService;
        _collectionServiceClient = collectionServiceClient;
    }

    public async Task<List<CategoryDto>> GetCategories()
    {
        var categories = await _catalogStore.GetCategories();

        var result = categories.Select(c => new CategoryDto
        {
            Id = c.Id,
            Name = c.Name,
            Capabilities = new CapabilityDto
            {
                SupportsStatus = c.Capabilities.SupportsStatus,
                AllowedStatuses = c.Capabilities.AllowedStatuses
            }
        }).ToList();

        return result;
    }
    public async Task<ObjectsResponseDto> GetObjects(
        string? query,
        int? categoryId,
        int cursor,
        int limit)
    {
        var objects = await _catalogStore.GetObjects(
            query,
            categoryId,
            cursor,
            limit
        );

        bool hasNextPage = objects.Count > limit;

        if (hasNextPage)
        {
            objects.RemoveAt(objects.Count - 1);
        }

        var result = new ObjectsResponseDto
        {
            NextCursor = hasNextPage ? cursor + limit : null
        };

        if (objects.Count == 0)
        {
            return result;
        }

        var ratingRequest = new GetRatingSummariesRequestDto
        {
            ObjectIds = objects.Select(x => x.Id).ToList()
        };

        Dictionary<int, RatingDto?> ratingsByObjectId = new();
        bool ratingsAvailable = false;

        try
        {
            var ratingResponse = await _collectionServiceClient
                .GetRatingSummariesAsync(ratingRequest);

            ratingsByObjectId = ratingResponse.Items
                .ToDictionary(x => x.ObjectId, x => x.RatingSummary);

            ratingsAvailable = true;
        }
        catch (HttpRequestException)
        {
        }
        catch (TaskCanceledException)
        {
        }

        foreach (var obj in objects)
        {
            string? imageUrl = null;

            if (obj.ImageKey != null)
            {
                imageUrl = await _objectStorageService.GetPresignedUrl(
                    obj.ImageKey,
                    TimeSpan.FromMinutes(15)
                );
            }

            result.Items.Add(new ObjectPreviewDto
            {
                id = obj.Id,
                title = obj.Title,
                CategoryId = obj.CategoryId,
                ImageUrl = imageUrl,
                RatingSummary = ratingsAvailable
                    ? ratingsByObjectId.GetValueOrDefault(
                        obj.Id,
                        new RatingDto
                        {
                            Average = null,
                            Count = 0
                        }
                    )
                    : null,

                RatingSummaryStatus = ratingsAvailable
                    ? RatingStatus.Available
                    : RatingStatus.Unavailable
            });
        }

        return result;
    }

    public async Task<CatalogObjectDto?> GetObjectByIdAsync(int id)
    {
        var catalogObject = await _catalogStore.GetObjectByIdAsync(id);
        if (catalogObject == null)
        {
            return null;
        }
        var ratingRequest = new GetRatingSummariesRequestDto
        {
            ObjectIds = new List<int> { id }
        };
        Dictionary<int, RatingDto?> ratingsByObjectId = new();
        bool ratingsAvailable = false;

        try
        {
            var ratingResponse = await _collectionServiceClient
                .GetRatingSummariesAsync(ratingRequest);

            ratingsByObjectId = ratingResponse.Items
                .ToDictionary(x => x.ObjectId, x => x.RatingSummary);

            ratingsAvailable = true;
        }
        catch (HttpRequestException)
        {
        }
        catch (TaskCanceledException)
        {
        }
        string? ImageUrl = null;
        if (catalogObject.ImageKey != null)
        {
            ImageUrl = await _objectStorageService.GetPresignedUrl(catalogObject.ImageKey, TimeSpan.FromMinutes(15));
        }
        return new CatalogObjectDto
        {
            Id = catalogObject.Id,
            Title = catalogObject.Title,
            Description = catalogObject.Description,
            CategoryId = catalogObject.CategoryId,
            ImageUrl = ImageUrl,
            RatingSummary = ratingsAvailable
                ? ratingsByObjectId.GetValueOrDefault(
                    catalogObject.Id,
                    new RatingDto { Average = null, Count = 0}
                ) : null,
            RatingSummaryStatus = ratingsAvailable
                ? RatingStatus.Available
                : RatingStatus.Unavailable
        };
    }

    public async Task<ResolveCatalogObjectsResponseDto> ResolveObjectsAsync(
        ResolveCatalogObjectsRequestDto request)
    {
        var objects = await _catalogStore.GetObjectsByIdsAsync(request.ObjectIds);

        if (objects.Count == 0)
        {
            return new ResolveCatalogObjectsResponseDto
            {
                NotFoundIds = request.ObjectIds.Distinct().ToList()
            };
        }

        var ratingRequest = new GetRatingSummariesRequestDto
        {
            ObjectIds = objects.Select(x => x.Id).ToList()
        };

        Dictionary<int, RatingDto?> ratingsByObjectId = new();

        try
        {
            var ratingResponse = await _collectionServiceClient
                .GetRatingSummariesAsync(ratingRequest);

            ratingsByObjectId = ratingResponse.Items
                .ToDictionary(x => x.ObjectId, x => x.RatingSummary);
        }
        catch (HttpRequestException)
        {
        }
        catch (TaskCanceledException)
        {
        }

        var result = new ResolveCatalogObjectsResponseDto();

        foreach (var obj in objects)
        {
            string? imageUrl = null;

            if (obj.ImageKey != null)
            {
                imageUrl = await _objectStorageService.GetPresignedUrl(
                    obj.ImageKey,
                    TimeSpan.FromMinutes(15)
                );
            }

            result.Items.Add(new ResolvedCatalogObjectDto
            {
                Id = obj.Id,
                Title = obj.Title,
                CategoryId = obj.CategoryId,
                ImageUrl = imageUrl,
                Capabilities = new CapabilityDto
                {
                    SupportsStatus = obj.Category.Capabilities.SupportsStatus,
                    AllowedStatuses = obj.Category.Capabilities.AllowedStatuses
                },
                RatingSummary = ratingsByObjectId.GetValueOrDefault(
                    obj.Id,
                    new RatingDto
                    {
                        Average = null,
                        Count = 0
                    }
                )
            });
        }

        var foundIds = objects.Select(x => x.Id).ToHashSet();

        result.NotFoundIds = request.ObjectIds
            .Distinct()
            .Where(id => !foundIds.Contains(id))
            .ToList();

        return result;
    }

    public async Task<CatalogSubmissionsDto> GetPendingSubmissionsAsync()
    {
        var submissions = await _catalogStore.GetPendingSubmissionsAsync();

        var result = new CatalogSubmissionsDto();

        foreach (var submission in submissions)
        {
            string? imageUrl = null;

            if (submission.ImageKey != null)
            {
                imageUrl = await _objectStorageService.GetPresignedUrl(
                    submission.ImageKey,
                    TimeSpan.FromMinutes(15)
                );
            }

            result.Items.Add(new CatalogSubmissionItemDto
            {
                Id = submission.Id,
                Title = submission.Title,
                Description = submission.Description,
                CategoryId = submission.CategoryId,
                ProposedCategoryName = submission.ProposedCategoryName,
                Status = submission.Status,
                CreatedAt = submission.CreatedAt,
                ImageUrl = imageUrl,
                ResultObjectId = submission.ResultObjectId,
                RejectionReason = submission.RejectionReason
            });
        }

        return result;
    }
}
