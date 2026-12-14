using Lkd.Mapeamento.Api.Catalog;
using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;

namespace Lkd.Mapeamento.Api.Mapping;

/// <summary>
/// A interface DA APLICAÇÃO para mapeamento: services, controllers e repository só conhecem isto.
/// Duas implementações, escolhidas por <c>App:Mapper</c> (env <c>App__Mapper</c>):
/// <list type="bullet">
///   <item><c>mapperly</c> (padrão) — <see cref="Mapperly.MapperlyProductMapping"/>: código gerado em COMPILE-TIME
///   pelo source generator do Roslyn (o par do MapStruct no Java).</item>
///   <item><c>automapper</c> (comparação) — <see cref="AutoMapper.AutoMapperProductMapping"/>: convenção + expressões
///   compiladas em RUNTIME (o mapper mais usado no .NET). Serve para comparar, no MESMO app, o custo em RAM e em bytes
///   por mapeamento (peça 6) e o momento em que o erro aparece (peça 5).</item>
/// </list>
/// </summary>
public interface IProductMapping
{
    /// <summary><c>"mapperly"</c> ou <c>"automapper"</c> (sai no <c>/health</c> e no <c>/api/diagnostics/*</c>).</summary>
    string Name { get; }

    ProductResponse ToResponse(Product product);

    /// <summary>POST/PUT. <c>Id</c> e <c>CreatedAt</c> ficam para o service.</summary>
    Product ToEntity(ProductRequest request);

    /// <summary>Peça 4 — aplica o patch SOBRE a entidade, ignorando o que veio <c>null</c>.</summary>
    void ApplyPatch(ProductPatch patch, Product product);

    /// <summary>Peça 2 — converte para o tipo escolhido em runtime (<c>ProductResponse</c>, <c>ProductCard</c> ou <c>ProductLabel</c>).</summary>
    object ToShape(Product product, Type shapeType);

    /// <summary>Peça 3 — projeção que o LINQ do driver do Mongo traduz para <c>$project</c>.</summary>
    IQueryable<ProductCard> ProjectToCard(IQueryable<Product> query);

    /// <summary>Peça 1 (showcase) e o microbenchmark da peça 6 (<c>/api/diagnostics/mapping-cost</c>).</summary>
    CatalogEntryView ToView(CatalogEntry entry);
}
