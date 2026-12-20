using CatalogService.DTOs;

namespace CatalogService.Services;

public class ErrorResponseFactory
{
    public static ErrorResponseDto Create(
        string code,
        string message,
        string requestId,
        Dictionary<string, string>? fields = null
    )
    {
        return new ErrorResponseDto
        {
            error = new ErrorDto
            {
                code = code,
                message = message,
                fields = fields
            },
            request_id = requestId
        };
    }
}