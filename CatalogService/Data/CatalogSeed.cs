using CatalogService.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace CatalogService.Data;

public static class CatalogSeed
{
    private static readonly Dictionary<string, List<string>> Categories = new()
    {
        ["Книги"] = new()
        {
            "Хочу прочитать",
            "Читаю",
            "Прочитано",
            "Брошено"
        },
        ["Манга"] = new()
        {
            "Хочу прочитать",
            "Читаю",
            "Прочитано",
            "Брошено"
        },
        ["Видеоигры"] = new()
        {
            "Хочу пройти",
            "Прохожу",
            "Пройдено",
            "Брошено"
        },
        ["Фильмы"] = new()
        {
            "Хочу посмотреть",
            "Смотрю",
            "Просмотрено",
            "Брошено"
        },
        ["Сериалы"] = new()
        {
            "Хочу посмотреть",
            "Смотрю",
            "Просмотрено",
            "Брошено"
        },
        ["Аниме"] = new()
        {
            "Хочу посмотреть",
            "Смотрю",
            "Просмотрено",
            "Брошено"
        },
        ["Фигурки"] = new()
        {
            "Забронировано",
            "Ещё не вышло",
            "Куплено"
        }
    };
    public static async Task InitializeAsync(CatalogDbContext dbContext)
    {
        var existingCategories = await dbContext.Categories.ToListAsync();
        foreach (var (categoryName, allowedStatuses) in Categories)
        {
            var normalizedName = Regex.Replace(
                categoryName.Trim().ToLowerInvariant(),
                @"\s+",
                "_"
            );

            var category = existingCategories.FirstOrDefault(
                x => x.NormalizedName == normalizedName
            );

            if (category == null)
            {
                category = new Category
                {
                    Name = categoryName,
                    NormalizedName = normalizedName,
                    Capabilities = new Capability
                    {
                        SupportsStatus = true,
                        AllowedStatuses = new List<string>(allowedStatuses) 
                    }
                };

                dbContext.Categories.Add(category);
            }
            else
            {
                category.Capabilities.SupportsStatus = true;
                category.Capabilities.AllowedStatuses =
                    new List<string>(allowedStatuses);
            }
        }
        await dbContext.SaveChangesAsync();
    }
}