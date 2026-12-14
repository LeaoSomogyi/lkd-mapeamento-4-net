using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Tests.Infrastructure;
using static Lkd.Mapeamento.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.Mapeamento.Tests;

/// <summary>Peça 4 — <c>PATCH /api/products/{id}</c>: atualização parcial que ignora <c>null</c>, com cada mapper.</summary>
public abstract class PatchHttpTests<TFactory>(TFactory factory) : IClassFixture<TFactory>
    where TFactory : ApiFactory
{
    private const string UnknownId = "665f1f77bcf86cd799439011";

    private HttpClient Client(bool withApiKey = true)
    {
        var client = factory.CreateClient();
        if (withApiKey)
        {
            client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.ApiKey);
        }

        return client;
    }

    private async Task<ProductDto> CreateProductAsync()
    {
        var response = await Client().PostAsJsonAsync("/api/products", new { name = "Teclado", sku = "KB-001", price = 199.90m, stock = 10 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProductDto>())!;
    }

    private Task<HttpResponseMessage> PatchAsync(string id, string json, bool withApiKey = true) =>
        Client(withApiKey).PatchAsync($"/api/products/{id}", TestJson.Body(json));

    [Fact]
    public async Task Patch_with_only_price_keeps_everything_else()
    {
        var created = await CreateProductAsync();

        var response = await PatchAsync(created.Id, """{"price":149.90}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"price\":149.90", raw);

        var patched = await Client().GetFromJsonAsync<ProductDto>($"/api/products/{created.Id}");
        Assert.Equal(created with { Price = 149.90m }, patched); // name, sku, stock, createdAt, id intactos
    }

    [Fact]
    public async Task Null_is_ignored_not_applied()
    {
        var created = await CreateProductAsync();

        var response = await PatchAsync(created.Id, """{"name":null,"sku":null,"price":null,"stock":3}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var patched = await response.Content.ReadFromJsonAsync<ProductDto>();
        Assert.Equal(created with { Stock = 3 }, patched);
    }

    [Fact]
    public async Task Empty_object_is_valid_and_changes_nothing()
    {
        var created = await CreateProductAsync();

        var response = await PatchAsync(created.Id, "{}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(created, await response.Content.ReadFromJsonAsync<ProductDto>());
    }

    [Fact]
    public async Task Patch_is_persisted()
    {
        var created = await CreateProductAsync();

        await PatchAsync(created.Id, """{"name":"Teclado sem fio","stock":4}""");

        var raw = await Client().GetStringAsync($"/api/products/{created.Id}");
        Assert.Contains("\"name\":\"Teclado sem fio\"", raw);
        Assert.Contains("\"stock\":4", raw);
        Assert.Contains("\"price\":199.90", raw);
    }

    [Fact]
    public async Task Validation_only_checks_what_was_sent()
    {
        var created = await CreateProductAsync();

        var response = await PatchAsync(created.Id, """{"name":"   ","stock":-1}""");

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("One or more validation errors occurred.", root.GetProperty("title").GetString());
        Assert.Equal("See the 'errors' field for details.", root.GetProperty("detail").GetString());
        var errors = root.GetProperty("errors");
        Assert.Equal("name must not be blank", errors.GetProperty("name")[0].GetString());
        Assert.Equal("stock must be greater than or equal to 0", errors.GetProperty("stock")[0].GetString());
        Assert.False(errors.TryGetProperty("price", out _), errors.ToString());
        Assert.False(errors.TryGetProperty("sku", out _), errors.ToString());
    }

    [Fact]
    public async Task All_patch_messages_match_the_java_side()
    {
        var created = await CreateProductAsync();

        var response = await PatchAsync(created.Id, """{"name":"","sku":" ","price":0,"stock":-1}""");

        var errors = (await AssertProblem(response, HttpStatusCode.BadRequest)).GetProperty("errors");
        Assert.Equal("name must not be blank", errors.GetProperty("name")[0].GetString());
        Assert.Equal("sku must not be blank", errors.GetProperty("sku")[0].GetString());
        Assert.Equal("price must be greater than 0", errors.GetProperty("price")[0].GetString());
        Assert.Equal("stock must be greater than or equal to 0", errors.GetProperty("stock")[0].GetString());
    }

    [Fact]
    public async Task Patch_unknown_product_is_404()
    {
        var response = await PatchAsync(UnknownId, """{"stock":1}""");

        var root = await AssertProblem(response, HttpStatusCode.NotFound);
        Assert.Equal($"Product '{UnknownId}' was not found.", root.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Patch_without_api_key_is_401()
    {
        var created = await CreateProductAsync();

        var response = await PatchAsync(created.Id, """{"price":149.90}""", withApiKey: false);

        var root = await AssertProblem(response, HttpStatusCode.Unauthorized);
        Assert.Equal("Missing X-Api-Key header.", root.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Patch_without_api_key_and_invalid_body_is_400_not_401()
    {
        // DIFERENÇA INTENCIONAL da série (no Spring: 401). O ModelStateInvalidFilter roda antes do ApiKeyFilter.
        var response = await PatchAsync(UnknownId, """{"stock":-1}""", withApiKey: false);

        await AssertProblem(response, HttpStatusCode.BadRequest);
    }
}

public sealed class MapperlyPatchTests(ApiFactory factory) : PatchHttpTests<ApiFactory>(factory);

public sealed class AutoMapperPatchTests(AutoMapperApiFactory factory) : PatchHttpTests<AutoMapperApiFactory>(factory);

/// <summary>Peça 4 sem HTTP: o <c>ApplyPatch</c> dos dois mappers e o atributo de validação.</summary>
public sealed class PatchMappingTests
{
    private static Product Keyboard(DateTime createdAt) => new()
    {
        Id = "665f1c2e8a1b2c3d4e5f6a7b",
        Name = "Teclado",
        Sku = "KB-001",
        Price = 199.90m,
        Stock = 10,
        CreatedAt = createdAt,
    };

    /// <summary>
    /// A pegadinha clássica do AutoMapper: com <c>Condition</c> mal escrita, <c>decimal?</c> nulo chega como <c>0</c> e o
    /// PATCH zera o preço. Aqui o patch só traz <c>stock</c> (e depois só <c>name</c>): o preço precisa ficar.
    /// </summary>
    [Theory]
    [MemberData(nameof(TestMappings.Names), MemberType = typeof(TestMappings))]
    public void ApplyPatch_null_decimal_does_not_zero_the_price(string mapper)
    {
        var mapping = TestMappings.Create(mapper);
        var createdAt = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
        var product = Keyboard(createdAt);

        mapping.ApplyPatch(new ProductPatch { Stock = 3 }, product);

        Assert.Equal(199.90m, product.Price);   // e não 0
        Assert.Equal(3, product.Stock);
        Assert.Equal("Teclado", product.Name);
        Assert.Equal("KB-001", product.Sku);
        Assert.Equal("665f1c2e8a1b2c3d4e5f6a7b", product.Id);
        Assert.Equal(createdAt, product.CreatedAt);

        mapping.ApplyPatch(new ProductPatch { Name = "x" }, product);

        Assert.Equal("x", product.Name);
        Assert.Equal(199.90m, product.Price);   // {"name":"x"} mantém o preço
        Assert.Equal(3, product.Stock);         // ... e o estoque (int? nulo não vira 0)
    }

    [Theory]
    [MemberData(nameof(TestMappings.Names), MemberType = typeof(TestMappings))]
    public void ApplyPatch_applies_every_present_field(string mapper)
    {
        var product = new Product { Name = "A", Sku = "A-1", Price = 1m, Stock = 1 };

        TestMappings.Create(mapper).ApplyPatch(new ProductPatch { Name = "B", Sku = "B-1", Price = 2.50m, Stock = 2 }, product);

        Assert.Equal(("B", "B-1", 2.50m, 2), (product.Name, product.Sku, product.Price, product.Stock));
    }

    [Theory]
    [MemberData(nameof(TestMappings.Names), MemberType = typeof(TestMappings))]
    public void ApplyPatch_with_everything_null_changes_nothing(string mapper)
    {
        var createdAt = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
        var product = Keyboard(createdAt);

        TestMappings.Create(mapper).ApplyPatch(new ProductPatch(), product);

        Assert.Equal(
            ("665f1c2e8a1b2c3d4e5f6a7b", "Teclado", "KB-001", 199.90m, 10, createdAt),
            (product.Id, product.Name, product.Sku, product.Price, product.Stock, product.CreatedAt));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("Teclado", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("\t\n", false)]
    public void NotBlankIfPresent_accepts_null_and_rejects_blank(string? value, bool valid)
    {
        Assert.Equal(valid, new NotBlankIfPresentAttribute().IsValid(value));
    }

    [Fact]
    public void RegularExpression_alone_would_accept_the_empty_string()
    {
        // A pegadinha que justifica o atributo próprio: o [RegularExpression] só valida string NÃO vazia.
        var regex = new RegularExpressionAttribute(@"(?s).*\S.*");

        Assert.True(regex.IsValid(""));      // passaria!
        Assert.False(regex.IsValid("   "));  // só o "em branco com espaços" seria pego
    }
}
