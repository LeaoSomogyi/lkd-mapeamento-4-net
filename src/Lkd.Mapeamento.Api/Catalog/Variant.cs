namespace Lkd.Mapeamento.Api.Catalog;

/// <summary>Variação do produto (lista aninhada). <c>ColorName</c> vira <c>color</c> no DTO.</summary>
public sealed record Variant(string ColorName, int Stock);
