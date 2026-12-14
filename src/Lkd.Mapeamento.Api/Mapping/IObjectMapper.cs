namespace Lkd.Mapeamento.Api.Mapping;

/// <summary>
/// Peça 2 — conversão "objeto → tipo escolhido em RUNTIME". É o que o <c>ConversionService</c> do Spring oferece pronto
/// (<c>conversionService.convert(product, ProductCard.class)</c>). No ASP.NET Core não existe um equivalente: o
/// <c>IMapper.Map&lt;T&gt;(object)</c> que muita gente conhece é do AutoMapper (comercial desde a versão 15).
/// </summary>
/// <remarks>Implementação à mão em <see cref="MapperRegistry"/> (~40 linhas), registrada em <c>Configuration/MappingConfiguration.cs</c>.</remarks>
public interface IObjectMapper
{
    /// <summary>Existe um mapeamento registrado de <paramref name="sourceType"/> para <paramref name="targetType"/>?</summary>
    bool CanMap(Type sourceType, Type targetType);

    /// <summary>Mapeia para o tipo pedido. <see cref="InvalidOperationException"/> se o par não estiver registrado.</summary>
    object Map(object source, Type targetType);

    /// <summary>Versão genérica de <see cref="Map(object, Type)"/>.</summary>
    TTarget Map<TTarget>(object source) where TTarget : notnull;
}
