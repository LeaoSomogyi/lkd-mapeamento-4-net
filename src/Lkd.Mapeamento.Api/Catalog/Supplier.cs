namespace Lkd.Mapeamento.Api.Catalog;

/// <summary>
/// Fornecedor (objeto ANINHADO no <see cref="CatalogEntry"/>). No DTO ele vira duas propriedades planas,
/// <c>supplierName</c> e <c>supplierCountry</c>: o Mapperly achata SOZINHO, por convenção de nome
/// (<c>SupplierName</c> = <c>Supplier</c> + <c>Name</c>). O MapStruct pede um <c>@Mapping</c> para cada uma.
/// </summary>
public sealed record Supplier(string Name, string Country);
