namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// Shape <c>label</c>: <c>{"sku":"KB-001","text":"KB-001 | Teclado | 199.90"}</c>.
/// <c>text</c> é calculado a partir do produto INTEIRO (<c>ForMember(d =&gt; d.Text, o =&gt; o.MapFrom(s =&gt; LabelText(s)))</c> no AutoMapper; <c>[MapPropertyFromSource]</c> no Mapperly).
/// </summary>
public sealed record ProductLabel
{
    public required string Sku { get; init; }

    public required string Text { get; init; }
}
