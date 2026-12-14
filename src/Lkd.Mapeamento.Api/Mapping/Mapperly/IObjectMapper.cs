namespace Lkd.Mapeamento.Api.Mapping.Mapperly;

/// <summary>
/// Peça 2, no modo Mapperly (o padrão) — conversão "objeto → tipo escolhido em RUNTIME". É o que o <c>ConversionService</c>
/// do Spring e o <c>IMapper.Map(obj, tipoOrigem, tipoDestino)</c> do AutoMapper oferecem prontos. O ASP.NET Core em si
/// não tem, e o Mapperly gera métodos tipados: aqui fica à mão.
/// </summary>
/// <remarks>Implementação à mão em <see cref="MapperRegistry"/> (~40 linhas), montada no <see cref="MapperlyProductMapping"/>.</remarks>
public interface IObjectMapper
{
    /// <summary>Existe um mapeamento registrado de <paramref name="sourceType"/> para <paramref name="targetType"/>?</summary>
    bool CanMap(Type sourceType, Type targetType);

    /// <summary>Mapeia para o tipo pedido. <see cref="InvalidOperationException"/> se o par não estiver registrado.</summary>
    object Map(object source, Type targetType);

    /// <summary>Versão genérica de <see cref="Map(object, Type)"/>.</summary>
    TTarget Map<TTarget>(object source) where TTarget : notnull;
}
