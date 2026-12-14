namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// Disponibilidade no CONTRATO da API. Sai como <c>"IN_STOCK"</c>, <c>"LOW_STOCK"</c>, <c>"OUT_OF_STOCK"</c> graças ao
/// <c>JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper)</c> (ver <c>Configuration/JsonConfiguration.cs</c>).
/// No Java: <c>IN_STOCK, LOW_STOCK, OUT_OF_STOCK</c> (o Jackson escreve o nome da constante).
/// </summary>
public enum Availability
{
    InStock,
    LowStock,
    OutOfStock,
}
