using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace Lkd.Mapeamento.Api.Repositories;

/// <summary>
/// Implementação com o driver oficial <c>MongoDB.Driver</c>. Scoped; o <see cref="IMongoClient"/>/
/// <see cref="IMongoDatabase"/> são singleton (pool de conexões, thread-safe).
/// </summary>
public sealed class MongoProductRepository : IProductRepository
{
    public const string CollectionName = "products";

    private readonly IMongoCollection<Product> _collection;
    private readonly IProductMapping _mapping;

    public MongoProductRepository(IMongoDatabase database, IProductMapping mapping)
    {
        _collection = database.GetCollection<Product>(CollectionName);
        _mapping = mapping;
    }

    /// <summary>
    /// Peça 3 — a consulta dos cards, num lugar só: ordena por id, limita e aplica a projeção do mapper ativo
    /// (AutoMapper: <c>ProjectTo&lt;ProductCard&gt;(config)</c>; Mapperly: <c>ProjectToCard</c> gerado).
    /// </summary>
    /// <remarks>
    /// Público e estático para o MESMO encadeamento ser usado aqui (sobre <c>collection.AsQueryable()</c>), no
    /// repository em memória dos testes (sobre uma lista) e no teste que imprime a MQL (<c>query.ToString()</c>).
    /// </remarks>
    public static IQueryable<ProductCard> CardsQuery(IQueryable<Product> products, int limit, IProductMapping mapping) =>
        mapping.ProjectToCard(
            products
                .OrderBy(product => product.Id)
                .Take(limit));

    public async Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var products = await _collection
            .Find(Builders<Product>.Filter.Empty)
            .ToListAsync(cancellationToken);

        return products;
    }

    public async Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        // Id que não é ObjectId => tratamos como "não encontrado" (404), igual ao repo Java.
        if (!ObjectId.TryParse(id, out _))
        {
            return null;
        }

        return await _collection
            .Find(Builders<Product>.Filter.Eq(p => p.Id, id))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        // Gera o ObjectId no cliente (explícito, sem depender de convenção do driver).
        product.Id ??= ObjectId.GenerateNewId().ToString();

        await _collection.InsertOneAsync(product, cancellationToken: cancellationToken);
        return product;
    }

    public async Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        if (product.Id is null || !ObjectId.TryParse(product.Id, out _))
        {
            return false;
        }

        var result = await _collection.ReplaceOneAsync(
            Builders<Product>.Filter.Eq(p => p.Id, product.Id),
            product,
            cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return false;
        }

        var result = await _collection.DeleteOneAsync(
            Builders<Product>.Filter.Eq(p => p.Id, id),
            cancellationToken);

        return result.DeletedCount > 0;
    }

    /// <summary>
    /// Peça 3 — <c>AsQueryable()</c> + <see cref="CardsQuery"/>: o LINQ do driver traduz o <c>Select</c> montado pelo
    /// mapper para <c>[{ $sort: { _id: 1 } }, { $limit: N }, { $project: { _id: "$_id", Title: "$name", Price: "$price" } }]</c>.
    /// </summary>
    /// <remarks>
    /// <c>MongoQueryable.ToListAsync</c> chamado na forma ESTÁTICA (lição do post #1): no .NET 10, o
    /// <c>System.Linq.AsyncEnumerable</c> também tem <c>ToListAsync</c> e a chamada como extensão fica ambígua.
    /// (<c>IAsyncCursorSourceExtensions.ToListAsync</c> não serve aqui: ela pede um <c>IAsyncCursorSource&lt;T&gt;</c>, e
    /// o tipo estático depois do <c>Select</c> é <c>IQueryable&lt;ProductCard&gt;</c>.)
    /// </remarks>
    public async Task<IReadOnlyList<ProductCard>> GetCardsAsync(int limit, CancellationToken cancellationToken = default)
    {
        var query = CardsQuery(_collection.AsQueryable(), limit, _mapping);
        return await MongoQueryable.ToListAsync(query, cancellationToken);
    }
}
