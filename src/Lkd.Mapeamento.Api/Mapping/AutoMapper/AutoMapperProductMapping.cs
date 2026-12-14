using AutoMapper;
using AutoMapper.QueryableExtensions;
using Lkd.Mapeamento.Api.Catalog;
using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;

namespace Lkd.Mapeamento.Api.Mapping.AutoMapper;

/// <summary>
/// COMPARAÇÃO (<c>App:Mapper=automapper</c>; o padrão é o Mapperly): cada método delega para o <see cref="IMapper"/> do AutoMapper,
/// que executa os planos compilados a partir dos profiles (<see cref="ProductProfile"/>, <see cref="CatalogProfile"/>).
/// </summary>
/// <remarks>
/// Singleton. O <see cref="IMapper"/> é registrado como transient pelo <c>AddAutoMapper</c>, mas é só um invólucro
/// leve: o que pesa (a configuração e os planos compilados) é o <c>IConfigurationProvider</c>, singleton.
/// </remarks>
public sealed class AutoMapperProductMapping(IMapper mapper) : IProductMapping
{
    public const string MapperName = "automapper";

    public string Name => MapperName;

    public ProductResponse ToResponse(Product product) => mapper.Map<ProductResponse>(product);

    public Product ToEntity(ProductRequest request) => mapper.Map<Product>(request);

    public void ApplyPatch(ProductPatch patch, Product product) => mapper.Map(patch, product);

    /// <summary>
    /// Peça 2 PRONTA: o tipo de destino é um <see cref="Type"/> escolhido em runtime. É o equivalente direto do
    /// <c>conversionService.convert(product, shapeType)</c> do Spring. Par sem <c>CreateMap</c> =
    /// <see cref="AutoMapperMappingException"/> ("Missing type map configuration or unsupported mapping").
    /// </summary>
    public object ToShape(Product product, Type shapeType) => mapper.Map(product, typeof(Product), shapeType);

    /// <summary>
    /// Peça 3: <c>ProjectTo</c> monta um <c>Select(x =&gt; new ProductCard { ... })</c> a partir do MESMO
    /// <c>CreateMap&lt;Product, ProductCard&gt;</c> (a projeção é calculada uma vez e cacheada na configuração).
    /// </summary>
    public IQueryable<ProductCard> ProjectToCard(IQueryable<Product> query) =>
        query.ProjectTo<ProductCard>(mapper.ConfigurationProvider);

    public CatalogEntryView ToView(CatalogEntry entry) => mapper.Map<CatalogEntryView>(entry);
}
