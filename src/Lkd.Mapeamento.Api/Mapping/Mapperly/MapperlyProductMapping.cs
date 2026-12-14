using Lkd.Mapeamento.Api.Catalog;
using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;

namespace Lkd.Mapeamento.Api.Mapping.Mapperly;

/// <summary>
/// PRINCIPAL (<c>App:Mapper=mapperly</c>, o padrão): o par do MapStruct no .NET. Cada método delega para um método
/// ESTÁTICO gerado pelo Mapperly no build (<see cref="ProductMapper"/>, <see cref="ProductPatchMapper"/>,
/// <see cref="CatalogEntryMapper"/>). Sem reflection, sem expressões compiladas em runtime, sem configuração no startup.
/// </summary>
/// <remarks>
/// O <see cref="ToShape"/> usa o <see cref="MapperRegistry"/> escrito à mão: é exatamente o que o <c>IMapper</c> do
/// AutoMapper (e o <c>ConversionService</c> do Spring) já tem pronto. É o item "o que o .NET não tem pronto" do post.
/// </remarks>
public sealed class MapperlyProductMapping : IProductMapping
{
    public const string MapperName = "mapperly";

    private readonly IObjectMapper _shapes = MapperRegistry.CreateBuilder()
        .Register<Product, ProductResponse>(ProductMapper.ToResponse)
        .Register<Product, ProductCard>(ProductMapper.ToCard)
        .Register<Product, ProductLabel>(ProductMapper.ToLabel)
        .Build();

    public string Name => MapperName;

    /// <summary>O registry à mão (para os testes da peça 2 conferirem os pares).</summary>
    public IObjectMapper Shapes => _shapes;

    public ProductResponse ToResponse(Product product) => ProductMapper.ToResponse(product);

    public Product ToEntity(ProductRequest request) => ProductMapper.ToEntity(request);

    public void ApplyPatch(ProductPatch patch, Product product) => ProductPatchMapper.ApplyPatch(patch, product);

    public object ToShape(Product product, Type shapeType) => _shapes.Map(product, shapeType);

    public IQueryable<ProductCard> ProjectToCard(IQueryable<Product> query) => ProductMapper.ProjectToCard(query);

    public CatalogEntryView ToView(CatalogEntry entry) => CatalogEntryMapper.ToView(entry);
}
