using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lkd.Mapeamento.Api.Controllers;
using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Mapping;
using Lkd.Mapeamento.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static Lkd.Mapeamento.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.Mapeamento.Tests;

/// <summary>Peça 2 — <c>?shape=detail|card|label</c>: o tipo de destino escolhido em runtime (registry à mão).</summary>
public sealed class ShapeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string UnknownId = "665f1f77bcf86cd799439011";

    private async Task<string> CreateProductAsync()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.ApiKey);
        var response = await client.PostAsJsonAsync("/api/products", new { name = "Teclado", sku = "KB-001", price = 199.90m, stock = 10 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ProductDto>();
        return created!.Id;
    }

    [Fact]
    public async Task Detail_is_the_default_and_the_explicit_shape()
    {
        var id = await CreateProductAsync();
        var client = factory.CreateClient();

        var noShape = await ReadJson(await client.GetAsync($"/api/products/{id}"));
        var detail = await ReadJson(await client.GetAsync($"/api/products/{id}?shape=detail"));

        var expectedKeys = new[] { "createdAt", "id", "name", "price", "sku", "stock" };
        Assert.Equal(expectedKeys, TestJson.Keys(noShape));
        Assert.Equal(expectedKeys, TestJson.Keys(detail));
        Assert.Equal(noShape.GetRawText(), detail.GetRawText());
    }

    [Fact]
    public async Task Card_has_id_title_and_price_with_scale()
    {
        var id = await CreateProductAsync();

        var raw = await factory.CreateClient().GetStringAsync($"/api/products/{id}?shape=card");

        Assert.Equal($$"""{"id":"{{id}}","title":"Teclado","price":199.90}""", raw);
    }

    [Fact]
    public async Task Label_text_keeps_the_decimal_scale_with_a_dot()
    {
        var id = await CreateProductAsync();

        var raw = await factory.CreateClient().GetStringAsync($"/api/products/{id}?shape=label");

        Assert.Equal("""{"sku":"KB-001","text":"KB-001 | Teclado | 199.90"}""", raw);
    }

    [Theory]
    [InlineData("xml")]
    [InlineData("CARD")]   // comparação exata, minúsculas
    [InlineData("")]       // vazio também é desconhecido (e não "detail")
    public async Task Unknown_shape_is_400_with_the_allowed_list(string shape)
    {
        var id = await CreateProductAsync();

        var response = await factory.CreateClient().GetAsync($"/api/products/{id}?shape={shape}");

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.1", root.GetProperty("type").GetString());
        Assert.Equal("Unknown shape", root.GetProperty("title").GetString());
        Assert.Equal(
            $"Shape '{shape}' is not supported. Use one of: card, detail, label.",
            root.GetProperty("detail").GetString());
        Assert.Equal($"/api/products/{id}", root.GetProperty("instance").GetString());
        Assert.Equal(
            new[] { "card", "detail", "label" },
            root.GetProperty("allowed").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Shape_is_checked_before_looking_up_the_product()
    {
        // Id inexistente + shape inválido = 400 (e não 404).
        var response = await factory.CreateClient().GetAsync($"/api/products/{UnknownId}?shape=xml");

        await AssertProblem(response, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("card")]
    [InlineData("label")]
    [InlineData("detail")]
    public async Task Known_shape_of_unknown_product_is_404(string shape)
    {
        var response = await factory.CreateClient().GetAsync($"/api/products/{UnknownId}?shape={shape}");

        var root = await AssertProblem(response, HttpStatusCode.NotFound);
        Assert.Equal($"Product '{UnknownId}' was not found.", root.GetProperty("detail").GetString());
    }

    [Fact]
    public void Every_shape_of_the_controller_is_registered_in_the_object_mapper()
    {
        // Se alguém adicionar um shape no dicionário do controller e esquecer o registro, o teste pega
        // (sem ele, o erro só apareceria em runtime: InvalidOperationException -> 500).
        var mapper = factory.Services.GetRequiredService<IObjectMapper>();

        foreach (var shapeType in ProductsController.Shapes.Values)
        {
            Assert.True(mapper.CanMap(typeof(Product), shapeType), shapeType.Name);
        }
    }

    [Fact]
    public async Task Card_and_label_json_never_have_null_fields()
    {
        var id = await CreateProductAsync();
        var client = factory.CreateClient();

        foreach (var shape in new[] { "card", "label", "detail" })
        {
            var json = await ReadJson(await client.GetAsync($"/api/products/{id}?shape={shape}"));
            Assert.DoesNotContain(json.EnumerateObject(), p => p.Value.ValueKind == JsonValueKind.Null);
        }
    }
}
