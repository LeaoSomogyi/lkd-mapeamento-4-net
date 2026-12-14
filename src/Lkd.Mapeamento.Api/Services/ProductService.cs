using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping;
using Lkd.Mapeamento.Api.Repositories;

namespace Lkd.Mapeamento.Api.Services;

/// <summary>
/// Regras do catálogo. <b>Scoped</b> (convenção da série para services no .NET).
/// Todo mapeamento entidade ⇄ DTO passa por <see cref="IProductMapping"/> (Mapperly por padrão; AutoMapper na comparação):
/// não sobrou nenhuma atribuição campo a campo escrita à mão.
/// </summary>
public sealed class ProductService(IProductRepository repository, IProductMapping mapping, TimeProvider timeProvider) : IProductService
{
    /// <summary>Padrão e limites do <c>?limit=</c> dos cards. Fora do intervalo: ajustado, sem erro.</summary>
    public const int DefaultLimit = 100;
    public const int MaxLimit = 1000;

    public static int ClampLimit(int? limit) => Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);

    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var products = await repository.GetAllAsync(cancellationToken);
        return products.Select(mapping.ToResponse).ToList();
    }

    public async Task<ProductResponse> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var product = await FindAsync(id, cancellationToken);
        return mapping.ToResponse(product);
    }

    public async Task<Product> FindAsync(string id, CancellationToken cancellationToken = default) =>
        await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new ProductNotFoundException(id);

    public Task<IReadOnlyList<ProductCard>> GetCardsAsync(int? limit, CancellationToken cancellationToken = default) =>
        repository.GetCardsAsync(ClampLimit(limit), cancellationToken);

    public async Task<ProductResponse> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default)
    {
        var product = mapping.ToEntity(request); // Name, Sku, Price, Stock
        product.CreatedAt = UtcNowMillis();      // ignorado no mapper (Ignore / [MapperIgnoreTarget]): é regra do service

        var created = await repository.AddAsync(product, cancellationToken);
        return mapping.ToResponse(created);
    }

    public async Task<ProductResponse> UpdateAsync(string id, ProductRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await FindAsync(id, cancellationToken);

        // PUT = substituição dos campos editáveis; id e createdAt vêm do documento atual.
        var product = mapping.ToEntity(request);
        product.Id = existing.Id;
        product.CreatedAt = existing.CreatedAt;

        if (!await repository.UpdateAsync(product, cancellationToken))
        {
            throw new ProductNotFoundException(id);
        }

        return mapping.ToResponse(product);
    }

    public async Task<ProductResponse> PatchAsync(string id, ProductPatch patch, CancellationToken cancellationToken = default)
    {
        var product = await FindAsync(id, cancellationToken);

        // AutoMapper: Map(patch, product) com Condition(srcMember != null). Mapperly: "if (patch.Price != null) ...".
        mapping.ApplyPatch(patch, product);

        if (!await repository.UpdateAsync(product, cancellationToken))
        {
            throw new ProductNotFoundException(id);
        }

        return mapping.ToResponse(product);
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!await repository.DeleteAsync(id, cancellationToken))
        {
            throw new ProductNotFoundException(id);
        }
    }

    /// <summary>
    /// O BSON date do Mongo guarda MILISSEGUNDOS. Truncamos aqui para que a resposta do POST
    /// seja idêntica à de um GET posterior (sem os 7 dígitos de ticks do .NET).
    /// </summary>
    private DateTime UtcNowMillis()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMillisecond));
    }
}
