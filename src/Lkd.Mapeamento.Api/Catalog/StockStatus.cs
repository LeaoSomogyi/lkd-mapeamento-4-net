namespace Lkd.Mapeamento.Api.Catalog;

/// <summary>
/// Situação de estoque no DOMÍNIO do showcase. Os nomes são diferentes do enum do DTO
/// (<see cref="Dtos.Availability"/>) de propósito: a peça 1 mostra o mapeamento enum → enum com <c>[MapEnumValue]</c>.
/// No Java: <c>AVAILABLE, LOW, SOLD_OUT</c>.
/// </summary>
public enum StockStatus
{
    Available,
    Low,
    SoldOut,
}
