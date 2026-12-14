using Lkd.Mapeamento.Api.Configuration;
using Lkd.Mapeamento.Api.Mapping;
using Lkd.Mapeamento.Api.Mapping.AutoMapper;
using Lkd.Mapeamento.Api.Mapping.Mapperly;
using Lkd.Mapeamento.Api.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Lkd.Mapeamento.Tests.Infrastructure;

/// <summary>
/// Sobe a API inteira em memória (TestServer) a partir do <c>Program</c> real — com
/// <c>ValidateScopes</c>/<c>ValidateOnBuild</c> e o <c>AssertConfigurationIsValid</c> do AutoMapper ligados —
/// trocando só o que encosta no Mongo. Mapper: Mapperly (o padrão). Ver <see cref="AutoMapperApiFactory"/>.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string ApiKey = "test-api-key";

    /// <summary>Hora fixa dos testes (já truncada em milissegundos).</summary>
    public static readonly DateTimeOffset FixedNow = new(2026, 12, 11, 12, 0, 0, 123, TimeSpan.Zero);

    /// <summary>O valor de <c>App:Mapper</c> desta factory.</summary>
    public virtual string Mapper => MapperlyProductMapping.MapperName;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // Chega ao builder.Configuration do Program.cs ANTES do AddLkdMapping (validado no post #2).
        builder.UseSetting(MappingConfiguration.MapperKey, Mapper);

        // O warning de licença do AutoMapper é conteúdo na API; nos testes, só polui a saída.
        builder.ConfigureLogging(logging => logging.AddFilter("LuckyPennySoftware.AutoMapper.License", LogLevel.None));

        builder.ConfigureTestServices(services =>
        {
            // 1) Sem Mongo: nem o client, nem o database, nem o repository Mongo ficam no container.
            //    Se sobrasse alguém dependendo deles, o ValidateOnBuild derrubaria a factory.
            services.RemoveAll<IMongoClient>();
            services.RemoveAll<IMongoDatabase>();
            services.RemoveAll<IProductRepository>();

            // 2) O fake em memória (singleton: o "banco" vive enquanto a factory viver).
            services.AddSingleton<IProductRepository, InMemoryProductRepository>();

            // 3) Relógio fixo (último registro vence).
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedNow));

            // 4) Chave conhecida pelos testes (PostConfigure roda depois de toda a configuração).
            services.PostConfigure<AppOptions>(options => options.ApiKey = ApiKey);

            // 5) Garantia extra (independe do UseSetting): a implementação de IProductMapping desta factory.
            services.RemoveAll<IProductMapping>();
            if (Mapper == AutoMapperProductMapping.MapperName)
            {
                services.AddSingleton<IProductMapping, AutoMapperProductMapping>();
            }
            else
            {
                services.AddSingleton<IProductMapping, MapperlyProductMapping>();
            }
        });
    }
}

/// <summary>A mesma API com <c>App:Mapper=automapper</c> (a comparação: expressões compiladas em runtime).</summary>
public sealed class AutoMapperApiFactory : ApiFactory
{
    public override string Mapper => AutoMapperProductMapping.MapperName;
}
