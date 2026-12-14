namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// Representação pública do produto (o shape <c>detail</c>). Serializado em camelCase (padrão do ASP.NET Core):
/// <c>{ "id", "name", "sku", "price", "stock", "createdAt" }</c>. Gerado por <c>ProductMapper.ToResponse</c>.
/// </summary>
public sealed record ProductResponse(
    string Id,
    string Name,
    string Sku,
    decimal Price,
    int Stock,
    DateTime CreatedAt);
