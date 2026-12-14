using AutoMapper;
using Lkd.Mapeamento.Api.Mapping;
using Lkd.Mapeamento.Api.Mapping.AutoMapper;
using Lkd.Mapeamento.Api.Mapping.Mapperly;
using Microsoft.Extensions.Logging.Abstractions;

namespace Lkd.Mapeamento.Tests.Infrastructure;

/// <summary>As duas implementações de <see cref="IProductMapping"/>, montadas sem HTTP (testes unitários).</summary>
public static class TestMappings
{
    public const string AutoMapperName = AutoMapperProductMapping.MapperName;
    public const string MapperlyName = MapperlyProductMapping.MapperName;

    /// <summary>
    /// UMA configuração para todos os testes (é cara de montar: reflection + compilação de expressões).
    /// Os mesmos profiles da API.
    /// </summary>
    public static readonly MapperConfiguration Configuration = new(
        cfg =>
        {
            cfg.AddProfile<ProductProfile>();
            cfg.AddProfile<CatalogProfile>();
        },
        NullLoggerFactory.Instance);

    public static TheoryData<string> Names => new() { MapperlyName, AutoMapperName };

    public static IProductMapping Create(string name) => name switch
    {
        AutoMapperName => new AutoMapperProductMapping(Configuration.CreateMapper()),
        MapperlyName => new MapperlyProductMapping(),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };
}
