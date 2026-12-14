using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;

namespace Lkd.Mapeamento.Api.Services;

/// <summary>
/// Regras de negócio do catálogo. Quando o produto não existe, lança
/// <see cref="ProductNotFoundException"/> (vira 404 no <c>GlobalExceptionHandler</c>).
/// </summary>
public interface IProductService
{
    Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<ProductResponse> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Peça 2 — a ENTIDADE, para o controller converter no shape escolhido em runtime (<c>IProductMapping.ToShape</c>).
    /// No Java, o controller também recebe o <c>Product</c> e o entrega ao <c>ConversionService</c>.
    /// </summary>
    Task<Product> FindAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Peça 3 — cards com projeção no banco. <paramref name="limit"/> ajustado a [1, 1000] (padrão 100).</summary>
    Task<IReadOnlyList<ProductCard>> GetCardsAsync(int? limit, CancellationToken cancellationToken = default);

    Task<ProductResponse> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default);

    Task<ProductResponse> UpdateAsync(string id, ProductRequest request, CancellationToken cancellationToken = default);

    /// <summary>Peça 4 — atualização parcial: só o que veio (e não é <c>null</c>) muda.</summary>
    Task<ProductResponse> PatchAsync(string id, ProductPatch patch, CancellationToken cancellationToken = default);

    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
