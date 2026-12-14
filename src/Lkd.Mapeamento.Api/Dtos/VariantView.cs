namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>Uma variação no contrato: <c>{"color":"preto","stock":5}</c> (no domínio: <c>ColorName</c>).</summary>
public sealed record VariantView(string Color, int Stock);
