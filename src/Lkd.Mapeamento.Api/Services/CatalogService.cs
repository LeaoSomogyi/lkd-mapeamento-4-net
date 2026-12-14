using Lkd.Mapeamento.Api.Catalog;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping;

namespace Lkd.Mapeamento.Api.Services;

/// <summary>
/// Peça 1 — devolve o showcase: um <see cref="CatalogEntry"/> FIXO (sem Mongo, determinístico) passado pelo mapper ativo
/// (<see cref="IProductMapping.ToView"/>: AutoMapper ou Mapperly).
/// Os valores são os mesmos do <c>CatalogService.java</c>.
/// </summary>
public sealed class CatalogService(IProductMapping mapping)
{
    /// <summary>O modelo de domínio do showcase (público para os testes unitários do mapper).</summary>
    public static readonly CatalogEntry Sample = new(
        Id: "665f1c2e8a1b2c3d4e5f6a7b",
        Name: "Teclado mecânico",
        Sku: "KB-001",
        Price: 199.90m, // o literal decimal guarda a escala: sai 199.90, não 199.9
        Status: StockStatus.Low,
        ReleaseDate: new DateOnly(2026, 12, 15),
        Supplier: new Supplier("ACME Periféricos Ltda", "BR"),
        InternalCode: "ACME-7781",
        Variants: [new Variant("preto", 5), new Variant("branco", 2)]);

    public CatalogEntryView GetShowcase() => mapping.ToView(Sample);
}
