using System.Collections.Concurrent;
using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping;
using Lkd.Mapeamento.Api.Repositories;
using MongoDB.Bson;

namespace Lkd.Mapeamento.Tests.Infrastructure;

/// <summary>
/// Fake em memória do repository: os testes exercitam o pipeline HTTP completo
/// (middlewares, filtros, formatters, controllers, services, mappers gerados) sem precisar de um MongoDB.
/// Imita o comportamento do repo real: id que não é ObjectId => "não encontrado"; cards ordenados por id.
/// </summary>
public sealed class InMemoryProductRepository(IProductMapping mapping) : IProductRepository
{
    private readonly ConcurrentDictionary<string, Product> _store = new();

    public Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Product>>(_store.Values.Select(Clone).ToList());

    public Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
        Task.FromResult<Product?>(ObjectId.TryParse(id, out _) && _store.TryGetValue(id, out var product)
            ? Clone(product)
            : null);

    public Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        product.Id ??= ObjectId.GenerateNewId().ToString();
        _store[product.Id] = Clone(product);
        return Task.FromResult(product);
    }

    public Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        if (product.Id is null || !_store.ContainsKey(product.Id))
        {
            return Task.FromResult(false);
        }

        _store[product.Id] = Clone(product);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_store.TryRemove(id, out _));

    /// <summary>
    /// O MESMO <see cref="MongoProductRepository.CardsQuery"/> (e, com ele, o <c>ProjectTo</c> do AutoMapper ou o
    /// <c>ProjectToCard</c> gerado pelo Mapperly) rodando em LINQ-to-Objects: o <c>Select</c> é compilado e executado em
    /// memória, sem Mongo.
    /// </summary>
    public Task<IReadOnlyList<ProductCard>> GetCardsAsync(int limit, CancellationToken cancellationToken = default)
    {
        // Pré-ordena com Ordinal (o hex do ObjectId ordena como o próprio ObjectId); o OrderBy do CardsQuery mantém a ordem.
        var snapshot = _store.Values.OrderBy(p => p.Id, StringComparer.Ordinal).Select(Clone).ToList();
        var cards = MongoProductRepository.CardsQuery(snapshot.AsQueryable(), limit, mapping).ToList();
        return Task.FromResult<IReadOnlyList<ProductCard>>(cards);
    }

    private static Product Clone(Product p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Sku = p.Sku,
        Price = p.Price,
        Stock = p.Stock,
        CreatedAt = p.CreatedAt,
    };
}
