namespace CatalogService.Services;
using CatalogService.DTOs;
using System.Net.Http;
using CatalogService.Configuration;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;

public class CollectionServiceClient : ICollectionServiceClient
{
    private readonly HttpClient _httpClient;
    private readonly CollectionServiceOptions _options;
    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower
    };

    public CollectionServiceClient(
        HttpClient httpClient,
        IOptions<CollectionServiceOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
    }

    public async Task<GetRatingSummariesResponseDto> GetRatingSummariesAsync(
        GetRatingSummariesRequestDto requestDto)
    {
        using var requestMessage = new HttpRequestMessage(HttpMethod.Post,
            _options.RatingSummariesEndpoint);
        requestMessage.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", _options.ServiceToken);
        requestMessage.Content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(requestDto, JsonOptions),
            System.Text.Encoding.UTF8,
            "application/json");

        using var response = await _httpClient.SendAsync(requestMessage);
        response.EnsureSuccessStatusCode();

        var responseContent = await response.Content.ReadAsStringAsync();
        var responseData =
            System.Text.Json.JsonSerializer
                .Deserialize<GetRatingSummariesResponseDto>(responseContent, JsonOptions);

        if (responseData == null)
        {
            throw new InvalidOperationException("Ответ CollectionService пустой");
        }

        return responseData;
    }
}
