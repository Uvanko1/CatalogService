namespace CatalogService.Controllers;
using CatalogService.DTOs;
using Microsoft.AspNetCore.Mvc;
using CatalogService.Services;
using Microsoft.Extensions.Options;
using CatalogService.Configuration;
using System.Net.Http.Headers;

[ApiController]
[Route("internal/catalog")]
public class InternalController : ControllerBase
{
    private readonly CatalogQueryService _catalogQueryService;
    private readonly InternalServiceOptions _internalServiceOptions;
    private readonly ISubmissionDecisionService _submissionDecisionService;

    public InternalController(
        CatalogQueryService catalogQueryService,
        ISubmissionDecisionService submissionDecisionService,
        IOptions<InternalServiceOptions> internalServiceOptions)
    {
        _internalServiceOptions = internalServiceOptions.Value;
        _catalogQueryService = catalogQueryService;
        _submissionDecisionService = submissionDecisionService;
    }

    private bool IsAuthorized(string expectedToken)
    {
        var authorizationHeader = Request.Headers.Authorization.ToString();

        return
            !string.IsNullOrWhiteSpace(expectedToken)
            && AuthenticationHeaderValue.TryParse(
                authorizationHeader,
                out var authorization
            )
            && string.Equals(
                authorization.Scheme,
                "Bearer",
                StringComparison.OrdinalIgnoreCase
            )
            && !string.IsNullOrWhiteSpace(authorization.Parameter)
            && string.Equals(
                authorization.Parameter,
                expectedToken,
                StringComparison.Ordinal
            );
    }

    [HttpPost("objects/resolve")]
    public async Task<ActionResult<ResolveCatalogObjectsResponseDto>> ResolveObjects(
        [FromBody] ResolveCatalogObjectsRequestDto request)
    {
        if (
            !IsAuthorized(_internalServiceOptions.CommunityServiceToken) ||
            !IsAuthorized(_internalServiceOptions.CollectionServiceToken)
        )
        {
            return Unauthorized(
                ErrorResponseFactory.Create(
                    "UNAUTHORIZED",
                    "Недействительный служебный токен",
                    HttpContext.TraceIdentifier
                )
            );
        }
        var result = await _catalogQueryService.ResolveObjectsAsync(request);
        return Ok(result);
    }

    [HttpGet("submissions")]
    public async Task<ActionResult<CatalogSubmissionsDto>> GetSubmissions()
    {
        if (!IsAuthorized(_internalServiceOptions.ModerationServiceToken))
        {
            return Unauthorized(
                ErrorResponseFactory.Create(
                    "UNAUTHORIZED",
                    "Недействительный служебный токен",
                    HttpContext.TraceIdentifier
                )
            );
        }

        var result = await _catalogQueryService.GetPendingSubmissionsAsync();

        return Ok(result);
    }

    [HttpPost("submissions/{id:int}/decision")]
    public async Task<ActionResult<SubmissionDecisionResponseDto>> ApplyDecision(
        int id,
        [FromBody] SubmissionDecisionDto request)
    {
        if (!IsAuthorized(_internalServiceOptions.ModerationServiceToken))
        {
            return Unauthorized(
                ErrorResponseFactory.Create(
                    "UNAUTHORIZED",
                    "Недействительный служебный токен",
                    HttpContext.TraceIdentifier
                )
            );
        }

        try
        {
            var result = await _submissionDecisionService.ApplyDecisionAsync(
                id,
                request
            );

            return Ok(new SubmissionDecisionResponseDto
            {
                OperationId = result.OperationId,
                SubmissionId = result.SubmissionId,
                Action = result.Action,
                ResultObjectId = result.ResultObjectId,
                ResultCategoryId = result.ResultCategoryId,
                CreatedAt = result.CreatedAt
            });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(
                ErrorResponseFactory.Create(
                    "NOT_FOUND",
                    ex.Message,
                    HttpContext.TraceIdentifier
                )
            );
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(
                ErrorResponseFactory.Create(
                    "CONFLICT",
                    ex.Message,
                    HttpContext.TraceIdentifier
                )
            );
        }
        catch (ArgumentException ex)
        {
            return BadRequest(
                ErrorResponseFactory.Create(
                    "VALIDATION_ERROR",
                    ex.Message,
                    HttpContext.TraceIdentifier
                )
            );
        }
    }

    [HttpGet("decision-operations/{operation_id:guid}")]
    public async Task<ActionResult<SubmissionDecisionResponseDto>> GetDecisionOperation(
        [FromRoute(Name = "operation_id")] Guid operationId)
    {
        if (!IsAuthorized(_internalServiceOptions.ModerationServiceToken))
        {
            return Unauthorized(
                ErrorResponseFactory.Create(
                    "UNAUTHORIZED",
                    "Недействительный служебный токен",
                    HttpContext.TraceIdentifier
                )
            );
        }

        var result = await _submissionDecisionService
            .GetByOperationIdAsync(operationId);

        if (result == null)
        {
            return NotFound(
                ErrorResponseFactory.Create(
                    "NOT_FOUND",
                    "Операция принятия решения не найдена",
                    HttpContext.TraceIdentifier
                )
            );
        }

        return Ok(new SubmissionDecisionResponseDto
        {
            OperationId = result.OperationId,
            SubmissionId = result.SubmissionId,
            Action = result.Action,
            ResultObjectId = result.ResultObjectId,
            ResultCategoryId = result.ResultCategoryId,
            CreatedAt = result.CreatedAt
        });
    }
}
