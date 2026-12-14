using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Lkd.Mapeamento.Api.Catalog;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping;
using Lkd.Mapeamento.Api.Services;
using Lkd.Mapeamento.Tests.Infrastructure;

namespace Lkd.Mapeamento.Tests;

/// <summary>Peça 1 — mapeamento rico, regra por regra (HTTP e unitário, direto no mapper gerado).</summary>
public sealed class ShowcaseTests(ApiFactory factory) : IClassFixture<ApiFactory>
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

    [Fact]
    public void Mapper_flattens_nested_object_by_convention()
    {
        var view = CatalogEntryMapper.ToView(CatalogService.Sample);

        // Nenhum [MapProperty] para estes dois: SupplierName = Supplier + Name.
        Assert.Equal("ACME Periféricos Ltda", view.SupplierName);
        Assert.Equal("BR", view.SupplierCountry);
    }

    [Fact]
    public void Mapper_applies_each_rule()
    {
        var view = CatalogEntryMapper.ToView(CatalogService.Sample);

        Assert.Equal("Teclado mecânico", view.Title);
        Assert.Equal(Availability.LowStock, view.Availability);
        Assert.Equal("2026-12-15", view.ReleaseDate);
        Assert.Equal(7, view.TotalStock);
        Assert.Equal(new[] { new VariantView("preto", 5), new VariantView("branco", 2) }, view.Variants);
        Assert.Equal("199.90", view.Price.ToString(CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(StockStatus.Available, Availability.InStock)]
    [InlineData(StockStatus.Low, Availability.LowStock)]
    [InlineData(StockStatus.SoldOut, Availability.OutOfStock)]
    public void Enum_values_are_mapped_explicitly(StockStatus status, Availability expected)
    {
        var view = CatalogEntryMapper.ToView(CatalogService.Sample with { Status = status });

        Assert.Equal(expected, view.Availability);
    }

    [Fact]
    public void Release_date_format_does_not_depend_on_the_current_culture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("pt-BR");

            // A pegadinha que o StringFormat evita: o ToString() puro usa a cultura corrente.
            Assert.Equal("15/12/2026", new DateOnly(2026, 12, 15).ToString());

            // O mapper gerado usa o formato explícito "yyyy-MM-dd".
            Assert.Equal("2026-12-15", CatalogEntryMapper.ToView(CatalogService.Sample).ReleaseDate);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Total_stock_is_recalculated_from_the_variants()
    {
        var entry = CatalogService.Sample with { Variants = [new Variant("azul", 10), new Variant("verde", 0), new Variant("rosa", 3)] };

        var view = CatalogEntryMapper.ToView(entry);

        Assert.Equal(13, view.TotalStock);
        Assert.Equal(new[] { "azul", "verde", "rosa" }, view.Variants.Select(v => v.Color));
    }
}
