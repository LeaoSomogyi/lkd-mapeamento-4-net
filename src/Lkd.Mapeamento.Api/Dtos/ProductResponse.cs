namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// Representação pública do produto (o shape <c>detail</c>). Serializado em camelCase (padrão do ASP.NET Core):
/// <c>{ "id", "name", "sku", "price", "stock", "createdAt" }</c>. Mapeado por <c>CreateMap&lt;Product, ProductResponse&gt;</c> (AutoMapper) ou <c>ProductMapper.ToResponse</c> (Mapperly).
/// </summary>
public sealed record ProductResponse(
    string Id,
    string Name,
    string Sku,
    decimal Price,
    int Stock,
    DateTime CreatedAt);
