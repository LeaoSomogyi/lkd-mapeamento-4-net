using Lkd.Mapeamento.Api.Mapping;
using Lkd.Mapeamento.Api.Mapping.AutoMapper;
using Lkd.Mapeamento.Api.Mapping.Mapperly;

namespace Lkd.Mapeamento.Api.Configuration;

/// <summary>
/// Registra o AutoMapper (SEMPRE: o startup valida a configuração e os testes usam) e escolhe a implementação de
/// <see cref="IProductMapping"/> por <c>App:Mapper</c>: <c>automapper</c> (padrão) ou <c>mapperly</c> (baseline).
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

        var mapper = (configuration[MapperKey] ?? AutoMapperProductMapping.MapperName).Trim().ToLowerInvariant();
        switch (mapper)
        {
            case AutoMapperProductMapping.MapperName:
                services.AddSingleton<IProductMapping, AutoMapperProductMapping>();
                break;
            case MapperlyProductMapping.MapperName:
                services.AddSingleton<IProductMapping, MapperlyProductMapping>();
                break;
            default:
                throw new InvalidOperationException(
                    $"App:Mapper inválido: '{configuration[MapperKey]}'. Use 'automapper' (padrão) ou 'mapperly'.");
        }

        return services;
    }
}
