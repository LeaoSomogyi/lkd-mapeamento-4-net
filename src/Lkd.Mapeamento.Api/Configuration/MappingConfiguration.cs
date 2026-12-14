using Lkd.Mapeamento.Api.Mapping;
using Lkd.Mapeamento.Api.Mapping.AutoMapper;
using Lkd.Mapeamento.Api.Mapping.Mapperly;

namespace Lkd.Mapeamento.Api.Configuration;

/// <summary>
/// Registra o AutoMapper (SEMPRE: o modo automapper e os testes usam; no modo mapperly ninguém o resolve, então a configuração nem é montada) e escolhe a implementação de
/// <see cref="IProductMapping"/> por <c>App:Mapper</c>: <c>mapperly</c> (padrão, código gerado na compilação) ou
/// <c>automapper</c> (comparação: convenção + expressões compiladas em runtime).
/// </summary>
public static class MappingConfiguration
{
    public const string MapperKey = "App:Mapper";
    public const string LicenseKeyKey = "AutoMapper:LicenseKey";

    public static IServiceCollection AddLkdMapping(this IServiceCollection services, IConfiguration configuration)
    {
        // AutoMapper 16: IConfigurationProvider (a configuração com os planos compilados) = SINGLETON;
        // IMapper = transient (só um invólucro leve). Registrar UMA vez: criar MapperConfiguration por requisição
        // recompila tudo a cada chamada e é a pegadinha de memória clássica (ver README, "Consumo de RAM").
        services.AddAutoMapper(cfg =>
        {
            // Sem chave: o AutoMapper só registra um WARNING (categoria LuckyPennySoftware.AutoMapper.License) e
            // funciona igual. Com chave: AutoMapper:LicenseKey (ou a env AUTOMAPPER_LICENSE_KEY, lida pelo próprio
            // AutoMapper). NUNCA commitar a chave.
            cfg.LicenseKey = configuration[LicenseKeyKey];
            cfg.AddProfile<ProductProfile>();
            cfg.AddProfile<CatalogProfile>();
        });

        var mapper = (configuration[MapperKey] ?? MapperlyProductMapping.MapperName).Trim().ToLowerInvariant();
        switch (mapper)
        {
            case MapperlyProductMapping.MapperName:
                services.AddSingleton<IProductMapping, MapperlyProductMapping>();
                break;
            case AutoMapperProductMapping.MapperName:
                services.AddSingleton<IProductMapping, AutoMapperProductMapping>();
                break;
            default:
                throw new InvalidOperationException(
                    $"App:Mapper inválido: '{configuration[MapperKey]}'. Use 'mapperly' (padrão) ou 'automapper'.");
        }

        return services;
    }
}
