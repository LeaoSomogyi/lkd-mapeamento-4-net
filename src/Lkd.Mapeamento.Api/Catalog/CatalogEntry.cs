namespace Lkd.Mapeamento.Api.Catalog;

/// <summary>
/// Peça 1 — o "modelo rico" do showcase: renomeação, objeto aninhado, enum com nomes diferentes, data, lista e um
/// campo que NÃO deve sair na API (<see cref="InternalCode"/>). Record imutável, igual ao <c>CatalogEntry.java</c>.
/// </summary>
/// <remarks>Não vai para o Mongo: os dados são fixos (<see cref="Services.CatalogService"/>), para o endpoint ser determinístico.</remarks>
public sealed record CatalogEntry(
    string Id,
    string Name,
    string Sku,
    decimal Price,
    StockStatus Status,
    DateOnly ReleaseDate,
    Supplier Supplier,
    string InternalCode,
    IReadOnlyList<Variant> Variants);
