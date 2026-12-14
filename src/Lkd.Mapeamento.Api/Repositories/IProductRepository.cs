using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;

namespace Lkd.Mapeamento.Api.Repositories;

/// <summary>
/// Abstração de persistência — uma interface DO DOMÍNIO (as mesmas operações do <c>ProductRepository</c> do
/// repo Java). Implementada pelo <see cref="MongoProductRepository"/> (nos testes, por um fake em memória).
/// </summary>
public interface IProductRepository
{
    Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Retorna <c>null</c> se não existir OU se o id não for um ObjectId válido.</summary>
    Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary>Substitui o documento inteiro. <c>false</c> se não encontrou.</summary>
    Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary><c>false</c> se não encontrou.</summary>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Peça 3 — até <paramref name="limit"/> cards, ordenados por <c>_id</c> ascendente, com a projeção feita NO BANCO
    /// (só <c>_id</c>, <c>name</c> e <c>price</c> saem do Mongo). No Java: <c>List&lt;ProductCard&gt; findCards(int limit)</c>,
    /// com a lista de campos escrita à mão.
    /// </summary>
    Task<IReadOnlyList<ProductCard>> GetCardsAsync(int limit, CancellationToken cancellationToken = default);
}
