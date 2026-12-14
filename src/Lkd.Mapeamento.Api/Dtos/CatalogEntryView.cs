namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// Peça 1 — o DTO do showcase (<c>GET /api/mapping/showcase</c>), na ordem do contrato. Gerado a partir do
/// <see cref="Catalog.CatalogEntry"/> pelo <c>Mapping/CatalogEntryMapper.cs</c> (Mapperly).
/// </summary>
/// <remarks>
/// <para>
/// Record POSICIONAL: o Mapperly preenche tudo pelo construtor. Consequência boa: um parâmetro novo sem origem
/// (ex.: <c>string Color</c> aqui na lista) é <c>RMG013</c>, que já é ERRO por padrão. Uma propriedade <c>init</c> nova
/// no corpo do record é <c>RMG012</c>, que só vira erro por causa do <c>.editorconfig</c> (ver "Quebre o build de
/// propósito" no README).
/// </para>
/// <para><see cref="ReleaseDate"/> é <c>string</c> de propósito: o formato (<c>yyyy-MM-dd</c>) é decidido no MAPPER.</para>
/// </remarks>
public sealed record CatalogEntryView(
    string Id,
    string Title,
    string Sku,
    decimal Price,
    Availability Availability,
    string ReleaseDate,
    string SupplierName,
    string SupplierCountry,
    int TotalStock,
    IReadOnlyList<VariantView> Variants);
