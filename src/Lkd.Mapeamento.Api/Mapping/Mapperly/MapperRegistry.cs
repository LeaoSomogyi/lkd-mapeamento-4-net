using System.Collections.Frozen;

namespace Lkd.Mapeamento.Api.Mapping.Mapperly;

// Isto é o que o ConversionService do Spring e o IMapper do AutoMapper já fazem; com o Mapperly (métodos tipados), você escreve.

/// <summary>
/// Peça 2 — o "conversion service" à mão: um dicionário <c>(tipo origem, tipo destino) → função</c>, montado UMA vez no
/// startup com os métodos que o Mapperly gerou e congelado num <see cref="FrozenDictionary{TKey, TValue}"/>
/// (leitura otimizada, imutável, thread-safe).
/// </summary>
/// <remarks>
/// <para>
/// Diferenças conscientes em relação ao <c>ConversionService</c>: só o tipo EXATO da origem é procurado (nada de
/// hierarquia ou interfaces: o <c>Product</c> é <c>sealed</c>), e não há conversões "de brinde" (o Spring tem centenas,
/// inclusive o <c>ObjectToObjectConverter</c>, que usa <c>from</c>/<c>valueOf</c>/construtor por reflection).
/// Aqui só existe o que foi registrado.
/// </para>
/// <para>O custo por chamada: um lookup no dicionário + um cast + o método gerado (sem reflection).</para>
/// </remarks>
public sealed class MapperRegistry : IObjectMapper
{
    private readonly FrozenDictionary<(Type Source, Type Target), Func<object, object>> _maps;

    private MapperRegistry(FrozenDictionary<(Type Source, Type Target), Func<object, object>> maps) => _maps = maps;

    /// <summary>Os pares registrados (para diagnóstico e testes).</summary>
    public IReadOnlyCollection<(Type Source, Type Target)> Pairs => _maps.Keys;

    public static Builder CreateBuilder() => new();

    public bool CanMap(Type sourceType, Type targetType) => _maps.ContainsKey((sourceType, targetType));

    public object Map(object source, Type targetType)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(targetType);

        var sourceType = source.GetType();
        if (!_maps.TryGetValue((sourceType, targetType), out var map))
        {
            throw new InvalidOperationException(
                $"No mapping registered from '{sourceType.Name}' to '{targetType.Name}'.");
        }

        return map(source);
    }

    public TTarget Map<TTarget>(object source) where TTarget : notnull => (TTarget)Map(source, typeof(TTarget));

    /// <summary>Monta o registry. Último registro do mesmo par vence.</summary>
    public sealed class Builder
    {
        private readonly Dictionary<(Type Source, Type Target), Func<object, object>> _maps = new();

        public Builder Register<TSource, TTarget>(Func<TSource, TTarget> map)
            where TSource : notnull
            where TTarget : notnull
        {
            ArgumentNullException.ThrowIfNull(map);
            _maps[(typeof(TSource), typeof(TTarget))] = source => map((TSource)source);
            return this;
        }

        public MapperRegistry Build() => new(_maps.ToFrozenDictionary());
    }
}
