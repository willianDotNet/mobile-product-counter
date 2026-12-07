using CounterApi.Models;
using Microsoft.EntityFrameworkCore;

namespace CounterApi.Data;

public static class SeedData
{
    public static async Task EnsureSeededAsync(CounterDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.Products.AnyAsync(cancellationToken))
        {
            return;
        }

        var products = new List<Product>
        {
            new()
            {
                Sku = "ARZ-5KG-01",
                Barcode = "7891000100103",
                Name = "Arroz Branco Tipo 1 5kg",
                Category = "Mercearia",
                Unit = "pct",
                ExpectedQuantity = 42,
                Version = 1
            },
            new()
            {
                Sku = "FEJ-1KG-02",
                Barcode = "7891000100202",
                Name = "Feijão Carioca 1kg",
                Category = "Mercearia",
                Unit = "pct",
                ExpectedQuantity = 60,
                Version = 1
            },
            new()
            {
                Sku = "CAF-500G-03",
                Barcode = "7891000100301",
                Name = "Café Torrado e Moído 500g",
                Category = "Bebidas Quentes",
                Unit = "pct",
                ExpectedQuantity = 28,
                Version = 1
            },
            new()
            {
                Sku = "OLE-900ML-04",
                Barcode = "7891000100400",
                Name = "Óleo de Soja 900ml",
                Category = "Mercearia",
                Unit = "un",
                ExpectedQuantity = 35,
                Version = 1
            },
            new()
            {
                Sku = "LEI-1L-05",
                Barcode = "7891000100509",
                Name = "Leite Integral UHT 1L",
                Category = "Laticínios",
                Unit = "cx",
                ExpectedQuantity = 96,
                Version = 1
            },
            new()
            {
                Sku = "DET-500ML-06",
                Barcode = "7891000100608",
                Name = "Detergente Líquido Neutro 500ml",
                Category = "Limpeza",
                Unit = "un",
                ExpectedQuantity = 48,
                Version = 1
            },
            new()
            {
                Sku = "SAB-90G-07",
                Barcode = "7891000100707",
                Name = "Sabonete Hidratante 90g",
                Category = "Higiene",
                Unit = "un",
                ExpectedQuantity = 75,
                Version = 1
            },
            new()
            {
                Sku = "REF-2L-08",
                Barcode = "7891000100806",
                Name = "Refrigerante Guaraná 2L",
                Category = "Bebidas",
                Unit = "un",
                ExpectedQuantity = 30,
                Version = 1
            }
        };

        db.Products.AddRange(products);
        await db.SaveChangesAsync(cancellationToken);
    }
}
