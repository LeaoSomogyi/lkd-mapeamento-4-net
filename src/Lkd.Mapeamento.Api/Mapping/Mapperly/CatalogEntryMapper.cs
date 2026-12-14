using Lkd.Mapeamento.Api.Catalog;
using Lkd.Mapeamento.Api.Dtos;
using Riok.Mapperly.Abstractions;

namespace Lkd.Mapeamento.Api.Mapping.Mapperly;

/// <summary>
/// Peça 1 — mapeamento rico, regra por regra. Você escreve só a ASSINATURA (<c>partial</c>) e as exceções à convenção;
/// o source generator do Mapperly escreve o corpo em tempo de compilação (<c>CatalogEntryMapper.g.cs</c>, em
/// <c>obj/.../generated/Riok.Mapperly/</c>). Nada de reflection em runtime.
/// </summary>
/// <remarks>
/// <list type="table">
///   <item><term>mesmo nome</term><description><c>Id</c>, <c>Sku</c>, <c>Price</c>, <c>Variants</c>: automático.</description></item>
///   <item><term>renomear</term><description><c>Name</c> → <c>Title</c>: <c>[MapProperty]</c>.</description></item>
///   <item><term>achatar</term><description><c>Supplier.Name</c> → <c>SupplierName</c>, <c>Supplier.Country</c> →
///   <c>SupplierCountry</c>: AUTOMÁTICO por convenção de nome. Não há <c>[MapProperty]</c> para eles (no MapStruct,
///   precisa de um <c>@Mapping(source = "supplier.name")</c> para cada um).</description></item>
///   <item><term>enum → enum</term><description><c>Status</c> → <c>Availability</c>: <see cref="ToAvailability"/> com <c>[MapEnumValue]</c>.</description></item>
///   <item><term>data → texto</term><description><c>StringFormat = "yyyy-MM-dd"</c> (sem ele: <c>ToString()</c> da cultura corrente).</description></item>
///   <item><term>lista com renomeação</term><description><see cref="ToVariantView"/>, usado pelo gerador para cada item.</description></item>
///   <item><term>calculado</term><description><c>TotalStock</c> = soma de <c>Variants[].Stock</c>, via <c>Use = nameof(SumStock)</c>.</description></item>
///   <item><term>ignorado</term><description><c>InternalCode</c>: nada a fazer. <c>RequiredMappingStrategy.Target</c> só cobra o DESTINO.</description></item>
/// </list>
/// </remarks>
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, EnumMappingStrategy = EnumMappingStrategy.ByName)]
public static partial class CatalogEntryMapper
{
    [MapProperty(nameof(CatalogEntry.Name), nameof(CatalogEntryView.Title))]
    [MapProperty(nameof(CatalogEntry.Status), nameof(CatalogEntryView.Availability))]
    [MapProperty(nameof(CatalogEntry.ReleaseDate), nameof(CatalogEntryView.ReleaseDate), StringFormat = "yyyy-MM-dd")]
    [MapProperty(nameof(CatalogEntry.Variants), nameof(CatalogEntryView.TotalStock), Use = nameof(SumStock))]
    public static partial CatalogEntryView ToView(CatalogEntry entry);

    /// <summary>Item da lista: <c>ColorName</c> → <c>Color</c>. O gerador usa este método dentro do mapeamento da lista.</summary>
    [MapProperty(nameof(Variant.ColorName), nameof(VariantView.Color))]
    private static partial VariantView ToVariantView(Variant variant);

    /// <summary>
    /// Enum → enum com nomes diferentes. Com <c>EnumMappingStrategy.ByName</c> e nenhum nome em comum, TODOS os pares
    /// são explícitos; um valor novo em <see cref="StockStatus"/> sem par vira <c>RMG038</c> (erro pelo <c>.editorconfig</c>).
    /// </summary>
    [MapEnumValue(StockStatus.Available, Availability.InStock)]
    [MapEnumValue(StockStatus.Low, Availability.LowStock)]
    [MapEnumValue(StockStatus.SoldOut, Availability.OutOfStock)]
    private static partial Availability ToAvailability(StockStatus status);

    /// <summary>
    /// Método escrito à mão e referenciado por nome (<c>Use = nameof(SumStock)</c>). Os tipos precisam bater
    /// EXATAMENTE com os da origem (<c>IReadOnlyList&lt;Variant&gt;</c>) e do destino (<c>int</c>).
    /// No MapStruct: <c>@Named("sumStock")</c> + <c>qualifiedByName</c>.
    /// </summary>
    private static int SumStock(IReadOnlyList<Variant> variants) => variants.Sum(variant => variant.Stock);
}
