using System.Globalization;
using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;
using Riok.Mapperly.Abstractions;

namespace Lkd.Mapeamento.Api.Mapping.Mapperly;

/// <summary>
/// Todos os mapeamentos do produto, GERADOS pelo Mapperly em tempo de compilação. Substitui o <c>ProductMappings.cs</c>
/// escrito à mão até o post #3.
/// </summary>
/// <remarks>
/// <para>
/// Classe <c>static</c>: o Mapperly não precisa de DI (não há estado). No Spring, o MapStruct com
/// <c>componentModel = "spring"</c> gera um <c>@Component</c> que você injeta; aqui você chama o método estático
/// (ou a extensão: <c>product.ToResponse()</c>).
/// </para>
/// <para>
/// <c>RequiredMappingStrategy.Target</c>: todo membro do DESTINO precisa de origem (<c>RMG012</c>, erro pelo
/// <c>.editorconfig</c>); membro da origem sem uso (ex.: <c>Sku</c> no card) não incomoda. É o
/// <c>unmappedTargetPolicy = ERROR</c> do MapStruct.
/// </para>
/// <para>
/// O PATCH fica num mapper separado (<see cref="ProductPatchMapper"/>): <c>AllowNullPropertyAssignment</c> é
/// configuração do MAPPER inteiro (<c>[Mapper]</c>), não do método, na 4.3.
/// </para>
/// </remarks>
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, EnumMappingStrategy = EnumMappingStrategy.ByName)]
public static partial class ProductMapper
{
    /// <summary>Shape <c>detail</c>: tudo com o mesmo nome, nenhuma configuração.</summary>
    public static partial ProductResponse ToResponse(this Product product);

    /// <summary>
    /// Shape <c>card</c>. A regra <c>Name → Title</c> fica AQUI e vale também para a projeção <see cref="ProjectToCard"/>:
    /// o Mapperly usa a configuração deste método quando monta o <c>Select</c> do <c>IQueryable</c>.
    /// </summary>
    [MapProperty(nameof(Product.Name), nameof(ProductCard.Title))]
    [MapProperty(nameof(Product.Id), nameof(ProductCard.Id), Use = nameof(ObjectIdOf))]
    public static partial ProductCard ToCard(this Product product);

    /// <summary>
    /// Shape <c>label</c>: <c>Text</c> não vem de UMA propriedade, vem do produto inteiro (<c>[MapPropertyFromSource]</c>).
    /// No MapStruct: <c>@Mapping(target = "text", expression = "java(labelText(product))")</c>.
    /// </summary>
    [MapPropertyFromSource(nameof(ProductLabel.Text), Use = nameof(LabelText))]
    public static partial ProductLabel ToLabel(this Product product);

    /// <summary>
    /// Peça 3 — projeção no BANCO. O Mapperly gera um <c>Queryable.Select(query, x =&gt; new ProductCard { ... })</c>
    /// (uma árvore de expressão, não um delegate). O LINQ do driver do Mongo traduz essa árvore para
    /// <c>{ $project: { _id: "$_id", Title: "$name", Price: "$price" } }</c>: <c>sku</c>, <c>stock</c> e <c>createdAt</c>
    /// nem saem do Mongo. O MESMO método funciona em LINQ-to-Objects (o repository em memória dos testes usa).
    /// </summary>
    /// <remarks>
    /// Sem atributos aqui de propósito: a regra <c>Name → Title</c> vem do <see cref="ToCard"/> (mesmo par de tipos
    /// <c>Product → ProductCard</c>). Escrever a regra uma vez e ela valer para objeto E para consulta é o ponto forte.
    /// </remarks>
    public static partial IQueryable<ProductCard> ProjectToCard(this IQueryable<Product> query);

    /// <summary>
    /// POST/PUT: <c>ProductRequest → Product</c>. <c>Id</c> e <c>CreatedAt</c> são responsabilidade do service.
    /// No MapStruct: <c>@Mapping(target = "id", ignore = true)</c>.
    /// </summary>
    [MapperIgnoreTarget(nameof(Product.Id))]
    [MapperIgnoreTarget(nameof(Product.CreatedAt))]
    public static partial Product ToEntity(this ProductRequest request);

    /// <summary>
    /// <c>"KB-001 | Teclado | 199.90"</c>. <c>decimal.ToString(InvariantCulture)</c> preserva a ESCALA (<c>199.90</c>, não
    /// <c>199.9</c>) e usa ponto decimal em qualquer cultura (Java: <c>price.toPlainString()</c>).
    /// </summary>
    private static string LabelText(Product product) =>
        $"{product.Sku} | {product.Name} | {product.Price.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>
    /// <c>Product.Id</c> é <c>string?</c> (nulo só antes do insert); <c>ProductCard.Id</c> é <c>string</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// PEGADINHA da projeção: sem este método, o Mapperly resolve <c>string? → string</c> com <c>x.Id ?? ""</c>. Em
    /// memória tudo bem, mas dentro do <c>IQueryable</c> isso vira um <c>$ifNull</c> entre o <c>_id</c> (serializado como
    /// ObjectId) e a constante <c>""</c>, que o LINQ do driver não traduz ("argument serializers are not compatible").
    /// </para>
    /// <para>
    /// Expression-bodied de propósito: o Mapperly INLINA métodos assim dentro da projeção (vira só <c>x.Id</c>).
    /// <c>Default = false</c>: só é usado onde o <c>Use</c> pede, não em todo <c>string? → string</c> do mapper.
    /// </para>
    /// </remarks>
    [UserMapping(Default = false)]
    private static string ObjectIdOf(string? id) => id!;
}
