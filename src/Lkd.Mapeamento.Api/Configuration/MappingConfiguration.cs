using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping;

namespace Lkd.Mapeamento.Api.Configuration;

/// <summary>
/// Peça 2 — registra o <see cref="IObjectMapper"/> (singleton) com os três shapes do produto.
/// </summary>
/// <remarks>
/// <para>
/// No Spring isto não existe: cada mapper MapStruct estende <c>Converter&lt;Product, X&gt;</c>, vira bean
/// (<c>componentModel = "spring"</c>) e o Spring Boot o registra SOZINHO no <c>mvcConversionService</c>.
/// Aqui a lista é explícita: um par novo = uma linha nova.
/// </para>
/// <para>
/// Os mappers do Mapperly são métodos ESTÁTICOS e não vão para o container; quem vai é o registry (o único com
/// "estado": o dicionário). Os argumentos de tipo são explícitos porque o C# não infere <c>TSource</c> de um method group.
/// </para>
/// </remarks>
public static class MappingConfiguration
{
    public static IServiceCollection AddLkdMapping(this IServiceCollection services)
    {
        var registry = MapperRegistry.CreateBuilder()
            .Register<Product, ProductResponse>(ProductMapper.ToResponse)
            .Register<Product, ProductCard>(ProductMapper.ToCard)
            .Register<Product, ProductLabel>(ProductMapper.ToLabel)
            .Build();

        services.AddSingleton<IObjectMapper>(registry);
        return services;
    }
}
