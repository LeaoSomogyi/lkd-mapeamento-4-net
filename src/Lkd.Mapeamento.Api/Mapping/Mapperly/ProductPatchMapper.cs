using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;
using Riok.Mapperly.Abstractions;

namespace Lkd.Mapeamento.Api.Mapping.Mapperly;

/// <summary>
/// Peça 4 — atualização parcial: aplica um <see cref="ProductPatch"/> SOBRE um <see cref="Product"/> existente,
/// ignorando o que veio <c>null</c>. No MapStruct: <c>void applyPatch(ProductPatch patch, @MappingTarget Product product)</c>
/// com <c>NullValuePropertyMappingStrategy.IGNORE</c>.
/// </summary>
/// <remarks>
/// <para>
/// Mapper SEPARADO de propósito: na 4.3, <c>AllowNullPropertyAssignment</c> só existe no <c>[Mapper]</c> (vale para todos
/// os métodos da classe); não há um atributo por método. Ligar isso no <see cref="ProductMapper"/> mudaria também o
/// POST/PUT. (O <c>[MapperDefaults]</c> é do assembly inteiro, pior ainda.)
/// </para>
/// <para>
/// Método <c>void</c> com o destino como 2º parâmetro = "mapeie para este objeto que já existe". O código gerado é
/// <c>if (patch.Price != null) { product.Price = patch.Price.Value; }</c> — nada de <c>?? default</c> zerando o preço.
/// </para>
/// <para>
/// Honestidade: como as propriedades do <see cref="Product"/> NÃO são anuláveis, o Mapperly já pularia o <c>null</c>
/// mesmo com o padrão (<c>ThrowOnPropertyMappingNullMismatch = false</c>: "null para destino não anulável = ignora").
/// O <c>AllowNullPropertyAssignment = false</c> deixa a intenção explícita e cobre o dia em que o produto ganhar uma
/// propriedade anulável (ex.: <c>string? Description</c>): sem ele, <c>{"description":null}</c> APAGARIA o valor.
/// </para>
/// </remarks>
[Mapper(
    AllowNullPropertyAssignment = false,
    RequiredMappingStrategy = RequiredMappingStrategy.Target,
    EnumMappingStrategy = EnumMappingStrategy.ByName)]
public static partial class ProductPatchMapper
{
    /// <summary><c>Id</c> e <c>CreatedAt</c> nunca mudam (não existem no patch; ignorados explicitamente no destino).</summary>
    [MapperIgnoreTarget(nameof(Product.Id))]
    [MapperIgnoreTarget(nameof(Product.CreatedAt))]
    public static partial void ApplyPatch(ProductPatch patch, Product product);
}
