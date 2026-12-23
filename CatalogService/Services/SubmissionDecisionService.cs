using CatalogService.Models;
using CatalogService.DTOs;
using CatalogService.Models.Enums;
using System.Text.RegularExpressions;

namespace CatalogService.Services;

public class SubmissionDecisionService : ISubmissionDecisionService
{
    private readonly CatalogStore _catalogStore;

    public SubmissionDecisionService(CatalogStore catalogStore)
    {
        _catalogStore = catalogStore;
    }

    
    public async Task<SubmissionDecision> ApplyDecisionAsync(
        int submissionId,
        SubmissionDecisionDto submissionDecision)
    {
        ValidateDecision(submissionDecision);

        await using var transaction =
            await _catalogStore.BeginTransactionAsync();

        try
        {
            var submission =
                await _catalogStore.GetSubmissionForUpdateAsync(submissionId);

            if (submission == null)
            {
                throw new ApiException(
                    StatusCodes.Status404NotFound,
                    "SUBMISSION_NOT_FOUND",
                    "Заявка не найдена"
                );
            }

            var operationDecision =
                await _catalogStore.GetSubmissionDecisionByOperationIdAsync(
                    submissionDecision.OperationId
                );

            if (operationDecision != null)
            {
                if (operationDecision.SubmissionId != submissionId)
                {
                    throw new ApiException(
                        StatusCodes.Status409Conflict,
                        "OPERATION_ID_CONFLICT",
                        "OperationId уже использован для другой заявки"
                    );
                }

                bool sameDecision =
                    operationDecision.Action == submissionDecision.Action &&
                    operationDecision.ResolvedCategoryId == submissionDecision.ResolvedCategoryId &&
                    operationDecision.ResolvedCategoryName == submissionDecision.ResolvedCategoryName &&
                    operationDecision.RejectionReason == submissionDecision.RejectionReason;

                if (!sameDecision)
                {
                    throw new ApiException(
                        StatusCodes.Status409Conflict,
                        "OPERATION_ID_CONFLICT",
                        "OperationId уже использован с другими параметрами решения"
                    );
                }

                await transaction.CommitAsync();
                return operationDecision;
            }

            var existingDecision =
                await _catalogStore.GetSubmissionDecisionAsync(submissionId);

            if (existingDecision != null)
            {
                throw new ApiException(
                    StatusCodes.Status409Conflict,
                    "SUBMISSION_ALREADY_PROCESSED",
                    "Заявка уже обработана другой операцией"
                );
            }

            Category? category = null;
            CatalogObject? newObject = null;
            bool categoryCreated = false;

            if (submissionDecision.Action == SubmissionDecisionAction.Approve)
            {
                int? categoryId = submissionDecision.ResolvedCategoryId;
                string? categoryName = submissionDecision.ResolvedCategoryName;

                if (!categoryId.HasValue && categoryName is null)
                {
                    categoryId = submission.CategoryId;
                    categoryName = submission.ProposedCategoryName;
                }

                if (!string.IsNullOrWhiteSpace(categoryName))
                {
                    string normalizedName = Regex.Replace(
                        categoryName.Trim().ToLowerInvariant(),
                        @"\s+",
                        "_"
                    );

                    category = await _catalogStore
                        .GetCategoryByNormalizedNameAsync(normalizedName);

                    if (category == null)
                    {
                        category = new Category
                        {
                            Name = categoryName.Trim(),
                            NormalizedName = normalizedName
                        };

                        _catalogStore.AddCategory(category);
                        categoryCreated = true;
                    }
                }
                else if (categoryId.HasValue)
                {
                    category = await _catalogStore
                        .GetCategoryByIdAsync(categoryId.Value);

                    if (category == null)
                    {
                        throw new ApiException(
                            StatusCodes.Status404NotFound,
                            "CATEGORY_NOT_FOUND",
                            "Категория не найдена"
                        );
                    }
                }
                else
                {
                    throw new ApiException(
                        StatusCodes.Status400BadRequest,
                        "CATEGORY_REQUIRED",
                        "Необходимо указать категорию",
                        new Dictionary<string, string>
                        {
                            ["resolvedCategoryId"] = "Необходимо указать категорию",
                            ["resolvedCategoryName"] = "Необходимо указать категорию"
                        }
                    );
                }

                newObject = new CatalogObject
                {
                    Title = submission.Title,
                    Description = submission.Description,
                    ImageKey = submission.ImageKey,
                    Category = category
                };

                _catalogStore.AddCatalogObject(newObject);

                submission.Status = "approved";

                await _catalogStore.SaveAllChangesAsync();

                submission.ResultObjectId = newObject.Id;
            }
            else
            {
                submission.Status = "rejected";
                submission.RejectionReason =
                    string.IsNullOrWhiteSpace(submissionDecision.RejectionReason)
                        ? null
                        : submissionDecision.RejectionReason.Trim();
            }

            var decision = new SubmissionDecision
            {
                OperationId = submissionDecision.OperationId,
                SubmissionId = submissionId,
                Action = submissionDecision.Action,

                ResolvedCategoryId = categoryCreated ? null : category?.Id,
                ResolvedCategoryName = categoryCreated ? category?.Name : null,

                ResultObjectId = newObject?.Id,
                ResultCategoryId = category?.Id,

                RejectionReason = submissionDecision.Action == SubmissionDecisionAction.Reject
                    ? submissionDecision.RejectionReason?.Trim()
                    : null,

                CreatedAt = DateTime.UtcNow
            };

            _catalogStore.AddSubmissionDecision(decision);

            await _catalogStore.SaveAllChangesAsync();

            await transaction.CommitAsync();

            return decision;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static void ValidateDecision(SubmissionDecisionDto decision)
    {
        if (decision.OperationId == Guid.Empty)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "INVALID_OPERATION_ID",
                "OperationId не может быть пустым",
                new Dictionary<string, string>
                {
                    ["operationId"] = "OperationId не может быть пустым"
                }
            );
        }

        if (!Enum.IsDefined(typeof(SubmissionDecisionAction), decision.Action))
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "INVALID_ACTION",
                "Недопустимое действие",
                new Dictionary<string, string>
                {
                    ["action"] = "Недопустимое действие"
                }
            );
        }

        if (decision.Action == SubmissionDecisionAction.Approve)
        {
            bool hasCategoryId = decision.ResolvedCategoryId.HasValue;
            bool hasCategoryName = decision.ResolvedCategoryName is not null;

            if (hasCategoryId && hasCategoryName)
            {
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "CONFLICTING_CATEGORY_PARAMETERS",
                    "Нельзя одновременно указывать ID и название категории",
                    new Dictionary<string, string>
                    {
                        ["resolvedCategoryId"] = "Нельзя указывать одновременно с resolvedCategoryName",
                        ["resolvedCategoryName"] = "Нельзя указывать одновременно с resolvedCategoryId"
                    }
                );
            }

            if (hasCategoryId && decision.ResolvedCategoryId <= 0)
            {
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "INVALID_CATEGORY_ID",
                    "ID категории должен быть больше нуля",
                    new Dictionary<string, string>
                    {
                        ["resolvedCategoryId"] = "ID категории должен быть больше нуля"
                    }
                );
            }

            if (hasCategoryName)
            {
                if (string.IsNullOrWhiteSpace(decision.ResolvedCategoryName))
                {
                    throw new ApiException(
                        StatusCodes.Status400BadRequest,
                        "INVALID_CATEGORY_NAME",
                        "Название категории не может быть пустым",
                        new Dictionary<string, string>
                        {
                            ["resolvedCategoryName"] = "Название категории не может быть пустым"
                        }
                    );
                }

                if (decision.ResolvedCategoryName.Trim().Length > 100)
                {
                    throw new ApiException(
                        StatusCodes.Status400BadRequest,
                        "CATEGORY_NAME_TOO_LONG",
                        "Название категории не должно превышать 100 символов",
                        new Dictionary<string, string>
                        {
                            ["resolvedCategoryName"] = "Название категории не должно превышать 100 символов"
                        }
                    );
                }
            }

            if (decision.RejectionReason is not null)
            {
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "INVALID_REJECTION_REASON",
                    "При одобрении заявки нельзя указывать причину отклонения",
                    new Dictionary<string, string>
                    {
                        ["rejectionReason"] = "При одобрении заявки нельзя указывать причину отклонения"
                    }
                );
            }
        }
        else if (decision.Action == SubmissionDecisionAction.Reject)
        {
            if (decision.ResolvedCategoryId.HasValue ||
                decision.ResolvedCategoryName is not null)
            {
                var fields = new Dictionary<string, string>();

                if (decision.ResolvedCategoryId.HasValue)
                {
                    fields["resolvedCategoryId"] = "При отклонении заявки нельзя указывать категорию";
                }

                if (decision.ResolvedCategoryName is not null)
                {
                    fields["resolvedCategoryName"] = "При отклонении заявки нельзя указывать категорию";
                }

                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "CATEGORY_NOT_ALLOWED",
                    "При отклонении заявки нельзя указывать категорию",
                    fields
                );
            }

            if (decision.RejectionReason?.Length > 1000)
            {
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "REJECTION_REASON_TOO_LONG",
                    "Причина отклонения не должна превышать 1000 символов",
                    new Dictionary<string, string>
                    {
                        ["rejectionReason"] = "Причина отклонения не должна превышать 1000 символов"
                    }
                );
            }
        }
    }

    public async Task<SubmissionDecision?> GetByOperationIdAsync(Guid operationId)
    {
        return await _catalogStore.GetSubmissionDecisionByOperationIdAsync(
            operationId
        );
    }
}
