using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping;

namespace Lkd.Mapeamento.Tests;

/// <summary>Peça 2 — o "conversion service" à mão, sem HTTP.</summary>
public sealed class MapperRegistryTests
{
    private static readonly Product Keyboard = new()
    {
        Id = "665f1c2e8a1b2c3d4e5f6a7b",
        Name = "Teclado",
        Sku = "KB-001",
        Price = 199.90m,
        Stock = 10,
        CreatedAt = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc),
    };

    private static MapperRegistry CardOnly() =>
        MapperRegistry.CreateBuilder()
            .Register<Product, ProductCard>(ProductMapper.ToCard)
            .Build();

    [Fact]
    public void Registered_pair_is_mapped_by_the_generated_method()
    {
        var card = CardOnly().Map<ProductCard>(Keyboard);

        Assert.Equal(new ProductCard { Id = Keyboard.Id!, Title = "Teclado", Price = 199.90m }, card);
    }

    [Fact]
    public void Map_with_runtime_type_returns_the_target_type()
    {
        object result = CardOnly().Map(Keyboard, typeof(ProductCard));

        Assert.IsType<ProductCard>(result);
    }

    [Fact]
    public void CanMap_only_knows_registered_pairs()
    {
        var registry = CardOnly();

        Assert.True(registry.CanMap(typeof(Product), typeof(ProductCard)));
        Assert.False(registry.CanMap(typeof(Product), typeof(ProductLabel)));
        Assert.False(registry.CanMap(typeof(ProductCard), typeof(Product)));
    }

    [Fact]
    public void Unregistered_pair_throws_InvalidOperationException()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => CardOnly().Map(Keyboard, typeof(ProductLabel)));

        Assert.Equal("No mapping registered from 'Product' to 'ProductLabel'.", exception.Message);
    }

    [Fact]
    public void Application_registry_has_the_three_shapes()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Lkd.Mapeamento.Api.Configuration.MappingConfiguration.AddLkdMapping(services);
        var descriptor = Assert.Single(services);
        var registry = Assert.IsType<MapperRegistry>(descriptor.ImplementationInstance);

        Assert.Equal(
            new[] { "ProductCard", "ProductLabel", "ProductResponse" },
            registry.Pairs.Where(p => p.Source == typeof(Product)).Select(p => p.Target.Name).Order(StringComparer.Ordinal));
        Assert.Equal(3, registry.Pairs.Count);
    }

    [Fact]
    public void Label_is_built_from_the_whole_product()
    {
        var label = ProductMapper.ToLabel(Keyboard);

        Assert.Equal("KB-001", label.Sku);
        Assert.Equal("KB-001 | Teclado | 199.90", label.Text);
    }
}
