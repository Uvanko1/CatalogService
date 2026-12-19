namespace CatalogService.Configuration;

public class CollectionServiceOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public string RatingSummariesEndpoint { get; set; } =
        "/internal/objects/rating-summaries";
    public string ServiceToken { get; set; } = string.Empty;
}