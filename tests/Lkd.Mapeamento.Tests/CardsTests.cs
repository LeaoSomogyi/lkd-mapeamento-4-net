using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Repositories;
using Lkd.Mapeamento.Tests.Infrastructure;
using MongoDB.Driver;
using static Lkd.Mapeamento.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.Mapeamento.Tests;

/// <summary>Peça 3 — <c>GET /api/products/cards</c> pela API, com cada mapper.</summary>
public abstract class CardsHttpTests<TFactory>(TFactory factory) : IClassFixture<TFactory>
    where TFactory : ApiFactory
{
    private async Task<List<string>> CreateProductsAsync(int count)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.ApiKey);

        var ids = new List<string>();
        for (var i = 0; i < count; i++)
        {
            var response = await client.PostAsJsonAsync(
                "/api/products",
                new { name = $"Card {i}", sku = $"CARD-{i}", price = 10.50m + i, stock = i });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            ids.Add((await response.Content.ReadFromJsonAsync<ProductDto>())!.Id);
        }

        return ids;
    }

    [Fact]
    public async Task Cards_have_only_id_title_and_price_in_id_order()
    {
        var ids = await CreateProductsAsync(3);

        var cards = await ReadJson(await factory.CreateClient().GetAsync("/api/products/cards?limit=1000"));

        var items = cards.EnumerateArray().ToList();
        Assert.All(items, item => Assert.Equal(new[] { "id", "price", "title" }, TestJson.Keys(item)));

        var returnedIds = items.Select(item => item.GetProperty("id").GetString()!).ToList();
        Assert.Equal(returnedIds.Order(StringComparer.Ordinal), returnedIds);
        Assert.All(ids, id => Assert.Contains(id, returnedIds));

        var first = items.Single(item => item.GetProperty("id").GetString() == ids[0]);
        Assert.Equal("Card 0", first.GetProperty("title").GetString());
        Assert.Equal("10.50", TestJson.Raw(first, "price")); // escala preservada
    }

    [Theory]
    [InlineData("?limit=1", 1)]
    [InlineData("?limit=0", 1)]      // ajustado para 1, sem erro
    [InlineData("?limit=-5", 1)]
    [InlineData("?limit=2", 2)]
    public async Task Limit_is_respected_and_clamped(string query, int expected)
    {
        await CreateProductsAsync(3);

        var cards = await ReadJson(await factory.CreateClient().GetAsync($"/api/products/cards{query}"));

        Assert.Equal(expected, cards.GetArrayLength());
    }

    [Fact]
    public async Task Cards_route_is_not_confused_with_id()
    {
        // "cards" não é ObjectId: se caísse em {id}, seria 404.
        var response = await factory.CreateClient().GetAsync("/api/products/cards");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonValueKind.Array, (await ReadJson(response)).ValueKind);
    }

    [Fact]
    public async Task Non_numeric_limit_is_a_validation_error()
    {
        var response = await factory.CreateClient().GetAsync("/api/products/cards?limit=muitos");

        await AssertProblem(response, HttpStatusCode.BadRequest);
    }
}

public sealed class MapperlyCardsTests(ApiFactory factory) : CardsHttpTests<ApiFactory>(factory);

public sealed class AutoMapperCardsTests(AutoMapperApiFactory factory) : CardsHttpTests<AutoMapperApiFactory>(factory);

/// <summary>Peça 3 sem HTTP: a MQL que o driver monta a partir de cada mapper, e a mesma projeção em memória.</summary>
public sealed class CardsProjectionTests
{
    /// <summary>
    /// O "print" do post: a consulta que o driver vai mandar ao Mongo, a partir do <c>ProjectTo</c> do AutoMapper ou do
    /// <c>ProjectToCard</c> gerado pelo Mapperly. O <c>ToString()</c> do IQueryable do driver (LINQ3) só traduz: não conecta.
    /// </summary>
    [Theory]
    [MemberData(nameof(TestMappings.Names), MemberType = typeof(TestMappings))]
    public void Projection_becomes_a_project_stage_in_mongo(string mapper)
    {
        using var client = new MongoClient("mongodb://localhost:27017");
        var collection = client.GetDatabase("lkd").GetCollection<Product>(MongoProductRepository.CollectionName);

        var query = MongoProductRepository.CardsQuery(collection.AsQueryable(), 10, TestMappings.Create(mapper));
        var mql = query.ToString()!;

        // Em caso de falha de tradução o ToString() devolve a MENSAGEM do erro; o Assert abaixo mostra o texto.
        Assert.Contains("$project", mql);
        Assert.Matches(new Regex("\"\\$sort\"\\s*:\\s*\\{\\s*\"_id\"\\s*:\\s*1"), mql);
        Assert.Contains("$limit", mql);
        // title <- name: a regra do mapper (Name -> Title) virou o $project. O nome do campo de SAÍDA sai como a
        // propriedade C# ("Title"); o driver usa esse nome só para ler o resultado de volta no ProductCard.
        Assert.Matches(new Regex("\"[Tt]itle\"\\s*:\\s*\"\\$name\""), mql);
        Assert.Contains("\"$price\"", mql);
        // O que o card não usa nem sai do banco.
        Assert.DoesNotContain("$sku", mql);
        Assert.DoesNotContain("$stock", mql);
        Assert.DoesNotContain("$createdAt", mql);
        if (mapper == TestMappings.MapperlyName)
        {
            Assert.DoesNotContain("$ifNull", mql); // ver ProductMapper.ObjectIdOf (Mapperly)
        }
    }

    [Theory]
    [MemberData(nameof(TestMappings.Names), MemberType = typeof(TestMappings))]
    public void Same_projection_runs_in_memory(string mapper)
    {
        var products = new List<Product>
        {
            new() { Id = "665f1c2e8a1b2c3d4e5f6a02", Name = "B", Sku = "B-1", Price = 2.50m, Stock = 1 },
            new() { Id = "665f1c2e8a1b2c3d4e5f6a01", Name = "A", Sku = "A-1", Price = 1.00m, Stock = 1 },
        };

        var cards = MongoProductRepository.CardsQuery(products.AsQueryable(), 10, TestMappings.Create(mapper)).ToList();

        Assert.Equal(new[] { "A", "B" }, cards.Select(card => card.Title));
        Assert.Equal("665f1c2e8a1b2c3d4e5f6a01", cards[0].Id);
        Assert.Equal(2.50m, cards[1].Price);
    }
}
