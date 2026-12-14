namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// Shape <c>card</c> e item do <c>GET /api/products/cards</c>: <c>{"id","title","price"}</c>.
/// <c>title</c> vem de <c>Product.Name</c> (regra do <c>ProductProfile</c> no AutoMapper; do <c>ProductMapper.ToCard</c> no Mapperly).
/// </summary>
/// <remarks>
/// Propriedades <c>required ... { get; init; }</c> e NÃO record posicional: o <c>ProjectTo</c> do AutoMapper e o Mapperly
/// geram <c>new ProductCard { Id = ..., Title = ..., Price = ... }</c>, que na projeção (<c>IQueryable</c>, peça 3) vira um
/// <c>MemberInitExpression</c>. O LINQ do driver do Mongo traduz isso para <c>$project</c> sem precisar casar parâmetro
/// de construtor com propriedade. Bônus no Mapperly: <c>required</c> sem origem é o <c>RMG023</c>, ERRO por padrão.
/// </remarks>
public sealed record ProductCard
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public required decimal Price { get; init; }
}
