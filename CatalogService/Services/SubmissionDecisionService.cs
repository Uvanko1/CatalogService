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
                throw new KeyNotFoundException("Заявка не найдена");
            }

            var operationDecision =
                await _catalogStore.GetSubmissionDecisionByOperationIdAsync(
                    submissionDecision.OperationId
                );

            if (operationDecision != null)
            {
                if (operationDecision.SubmissionId != submissionId)
                {
                    throw new InvalidOperationException(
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
                    throw new InvalidOperationException(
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
                throw new InvalidOperationException(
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
                        throw new KeyNotFoundException("Категория не найдена");
                    }
                }
                else
                {
                    throw new ArgumentException("Необходимо указать категорию");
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
            throw new ArgumentException("OperationId не может быть пустым");
        }

        if (!Enum.IsDefined(typeof(SubmissionDecisionAction), decision.Action))
        {
            throw new ArgumentException("Недопустимое действие");
        }

        if (decision.Action == SubmissionDecisionAction.Approve)
        {
            bool hasCategoryId = decision.ResolvedCategoryId.HasValue;
            bool hasCategoryName = decision.ResolvedCategoryName is not null;

            if (hasCategoryId && hasCategoryName)
            {
                throw new ArgumentException(
                    "Нельзя одновременно указывать ID и название категории"
                );
            }

            if (hasCategoryId && decision.ResolvedCategoryId <= 0)
            {
                throw new ArgumentException(
                    "ID категории должен быть больше нуля"
                );
            }

            if (hasCategoryName)
            {
                if (string.IsNullOrWhiteSpace(decision.ResolvedCategoryName))
                {
                    throw new ArgumentException(
                        "Название категории не может быть пустым"
                    );
                }

                if (decision.ResolvedCategoryName.Trim().Length > 100)
                {
                    throw new ArgumentException(
                        "Название категории не должно превышать 100 символов"
                    );
                }
            }

            if (decision.RejectionReason is not null)
            {
                throw new ArgumentException(
                    "При одобрении заявки нельзя указывать причину отклонения"
                );
            }
        }
        else if (decision.Action == SubmissionDecisionAction.Reject)
        {
            if (decision.ResolvedCategoryId.HasValue ||
                decision.ResolvedCategoryName is not null)
            {
                throw new ArgumentException(
                    "При отклонении заявки нельзя указывать категорию"
                );
            }

            if (decision.RejectionReason?.Length > 1000)
            {
                throw new ArgumentException(
                    "Причина отклонения не должна превышать 1000 символов"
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
