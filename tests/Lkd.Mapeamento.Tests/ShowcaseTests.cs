using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Lkd.Mapeamento.Api.Catalog;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Services;
using Lkd.Mapeamento.Tests.Infrastructure;

namespace Lkd.Mapeamento.Tests;

/// <summary>Peça 1 — mapeamento rico pela API, rodando com cada mapper (mesmo JSON, byte a byte).</summary>
public abstract class ShowcaseHttpTests<TFactory>(TFactory factory) : IClassFixture<TFactory>
    where TFactory : ApiFactory
{
    // O MESMO JSON do smoke.sh (e do repo Java).
    private const string Expected =
        """{"id":"665f1c2e8a1b2c3d4e5f6a7b","title":"Teclado mecânico","sku":"KB-001","price":199.90,"availability":"LOW_STOCK","releaseDate":"2026-12-15","supplierName":"ACME Periféricos Ltda","supplierCountry":"BR","totalStock":7,"variants":[{"color":"preto","stock":5},{"color":"branco","stock":2}]}""";

    [Fact]
    public async Task Showcase_matches_the_contract()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "showcase-1");

        var response = await client.GetAsync("/api/mapping/showcase");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("showcase-1", Assert.Single(response.Headers.GetValues("X-Correlation-Id")));

        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Expected), JsonNode.Parse(raw)), raw);
        // Ordem das chaves igual à do contrato (record posicional nos dois mappers).
        Assert.Equal(Expected, raw);
    }

    [Fact]
    public async Task Showcase_raw_text_has_no_escapes_keeps_scale_and_hides_source_fields()
    {
        var raw = await factory.CreateClient().GetStringAsync("/api/mapping/showcase");

        Assert.Contains("\"title\":\"Teclado mecânico\"", raw);       // acento sem escape
        Assert.Contains("\"price\":199.90", raw);                     // escala do decimal
        Assert.Contains("\"availability\":\"LOW_STOCK\"", raw);       // enum → enum → string
        Assert.DoesNotContain("internalCode", raw);                   // origem ignorada
        Assert.DoesNotContain("colorName", raw);                      // renomeado na lista
        Assert.DoesNotContain("\"name\"", raw);                       // renomeado para title (e supplier achatado)
        Assert.DoesNotContain("\"supplier\"", raw);
    }
}

public sealed class MapperlyShowcaseTests(ApiFactory factory) : ShowcaseHttpTests<ApiFactory>(factory);

public sealed class AutoMapperShowcaseTests(AutoMapperApiFactory factory) : ShowcaseHttpTests<AutoMapperApiFactory>(factory);

/// <summary>Peça 1 — cada regra direto no mapper (sem HTTP), nos dois mappers.</summary>
public sealed class ShowcaseMappingTests
{
    [Theory]
    [MemberData(nameof(TestMappings.Names), MemberType = typeof(TestMappings))]
    public void Mapper_flattens_nested_object_by_convention(string mapper)
    {
        var view = TestMappings.Create(mapper).ToView(CatalogService.Sample);

        // Nenhuma regra para estes dois nos dois mappers: SupplierName = Supplier + Name.
        Assert.Equal("ACME Periféricos Ltda", view.SupplierName);
        Assert.Equal("BR", view.SupplierCountry);
    }

    [Theory]
    [MemberData(nameof(TestMappings.Names), MemberType = typeof(TestMappings))]
    public void Mapper_applies_each_rule(string mapper)
    {
        var view = TestMappings.Create(mapper).ToView(CatalogService.Sample);

        Assert.Equal("665f1c2e8a1b2c3d4e5f6a7b", view.Id);
        Assert.Equal("Teclado mecânico", view.Title);
        Assert.Equal(Availability.LowStock, view.Availability);
        Assert.Equal("2026-12-15", view.ReleaseDate);
        Assert.Equal(7, view.TotalStock);
        Assert.Equal(new[] { new VariantView("preto", 5), new VariantView("branco", 2) }, view.Variants);
        Assert.Equal("199.90", view.Price.ToString(CultureInfo.InvariantCulture));
    }

    public static TheoryData<string, StockStatus, Availability> EnumCases()
    {
        var data = new TheoryData<string, StockStatus, Availability>();
        foreach (var mapper in new[] { TestMappings.AutoMapperName, TestMappings.MapperlyName })
        {
            data.Add(mapper, StockStatus.Available, Availability.InStock);
            data.Add(mapper, StockStatus.Low, Availability.LowStock);
            data.Add(mapper, StockStatus.SoldOut, Availability.OutOfStock);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EnumCases))]
    public void Enum_values_are_mapped_explicitly(string mapper, StockStatus status, Availability expected)
    {
        var view = TestMappings.Create(mapper).ToView(CatalogService.Sample with { Status = status });

        Assert.Equal(expected, view.Availability);
    }

    [Theory]
    [MemberData(nameof(TestMappings.Names), MemberType = typeof(TestMappings))]
    public void Release_date_format_does_not_depend_on_the_current_culture(string mapper)
    {
        var mapping = TestMappings.Create(mapper);
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("pt-BR");

            // A pegadinha que o formato explícito evita: o ToString() puro usa a cultura corrente.
            Assert.Equal("15/12/2026", new DateOnly(2026, 12, 15).ToString());

            // AutoMapper: ToString("yyyy-MM-dd", InvariantCulture) no MapFrom. Mapperly: StringFormat.
            Assert.Equal("2026-12-15", mapping.ToView(CatalogService.Sample).ReleaseDate);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [MemberData(nameof(TestMappings.Names), MemberType = typeof(TestMappings))]
    public void Total_stock_is_recalculated_from_the_variants(string mapper)
    {
        var entry = CatalogService.Sample with { Variants = [new Variant("azul", 10), new Variant("verde", 0), new Variant("rosa", 3)] };

        var view = TestMappings.Create(mapper).ToView(entry);

        Assert.Equal(13, view.TotalStock);
        Assert.Equal(new[] { "azul", "verde", "rosa" }, view.Variants.Select(v => v.Color));
    }
}
