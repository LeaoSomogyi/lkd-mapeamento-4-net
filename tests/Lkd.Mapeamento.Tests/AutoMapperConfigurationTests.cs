using AutoMapper;
using Lkd.Mapeamento.Api.Catalog;
using Lkd.Mapeamento.Api.Configuration;
using Lkd.Mapeamento.Api.Mapping;
using Lkd.Mapeamento.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Lkd.Mapeamento.Tests;

/// <summary>
/// Peça 5 no AutoMapper (modo de comparação): a validação da configuração NÃO acontece sozinha. O MapStruct e o
/// Mapperly (padrão deste repo, RMG012 como erro) quebram o build; no AutoMapper, ou você chama
/// <c>AssertConfigurationIsValid()</c> (o jeito que a documentação do AutoMapper recomenda: num teste), ou
/// descobre em produção. Este repo chama em dois lugares: aqui e no startup (<c>App:ValidateMappings</c>).
/// </summary>
public sealed class AutoMapperConfigurationTests
{
    [Fact]
    public void Profiles_of_the_api_are_valid()
    {
        TestMappings.Configuration.AssertConfigurationIsValid();
    }

    /// <summary>"Quebre a configuração de propósito" (README): um destino com uma propriedade sem origem.</summary>
    [Fact]
    public void Destination_member_without_source_is_reported_by_the_validation_not_by_the_compiler()
    {
        // COMPILA normalmente. Sem o AssertConfigurationIsValid, Color sairia "" em produção, em silêncio.
        var configuration = new MapperConfiguration(
            cfg => cfg.CreateMap<CatalogEntry, BrokenCatalogView>()
                .ForMember(d => d.Title, o => o.MapFrom(s => s.Name)),
            NullLoggerFactory.Instance);

        var exception = Assert.Throws<AutoMapperConfigurationException>(configuration.AssertConfigurationIsValid);

        Assert.Contains("Unmapped members were found", exception.Message);
        Assert.Contains("Unmapped properties:", exception.Message);
        Assert.Contains("Color", exception.Message);
    }

    [Fact]
    public void Constructor_parameter_without_source_is_reported_too()
    {
        // Record posicional com um parâmetro que a origem não tem: nenhum construtor pode ser preenchido.
        // Pegadinha: com ForCtorParam no mapa, o erro pode sair já na MONTAGEM da configuração (o AutoMapper tenta
        // todos os construtores, inclusive o de cópia protegido do record, e o último não tem "Title"), e não só no
        // AssertConfigurationIsValid. Os dois caminhos são AutoMapperConfigurationException.
        var exception = Assert.Throws<AutoMapperConfigurationException>(() =>
        {
            var configuration = new MapperConfiguration(
                cfg => cfg.CreateMap<CatalogEntry, BrokenPositionalView>()
                    .ForCtorParam(nameof(BrokenPositionalView.Title), o => o.MapFrom(s => s.Name)),
                NullLoggerFactory.Instance);
            configuration.AssertConfigurationIsValid();
        });

        Assert.Contains("BrokenPositionalView", exception.Message);
    }

    public sealed class BrokenCatalogView
    {
        public string Title { get; set; } = string.Empty;

        public string Color { get; set; } = string.Empty;
    }

    public sealed record BrokenPositionalView(string Id, string Title, string Color);
}

/// <summary>
/// Pegadinha de RAM (peça 6): a configuração do AutoMapper (planos compilados) precisa ser criada UMA vez.
/// O <c>IMapper</c> é transient (invólucro leve), o <c>IConfigurationProvider</c> é singleton. Vale com o padrão
/// (Mapperly) também: o AutoMapper fica registrado sempre.
/// </summary>
public sealed class AutoMapperRegistrationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void Two_requests_share_the_same_configuration_provider()
    {
        // Cada requisição tem o seu escopo: dois escopos = duas "requisições".
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();

        var mapper1 = first.ServiceProvider.GetRequiredService<IMapper>();
        var mapper2 = second.ServiceProvider.GetRequiredService<IMapper>();

        Assert.NotSame(mapper1, mapper2);                                       // IMapper: transient
        Assert.Same(mapper1.ConfigurationProvider, mapper2.ConfigurationProvider); // a configuração: uma só
        Assert.Same(factory.Services.GetRequiredService<IConfigurationProvider>(), mapper1.ConfigurationProvider);
    }

    [Fact]
    public void Mapperly_is_the_default_mapper_and_AutoMapper_stays_registered()
    {
        // Revisão 3: o padrão é o Mapperly (AppOptions e appsettings.json; a ApiFactory padrão usa o mesmo valor).
        // O AutoMapper continua no container (alimenta o modo "automapper" e o AssertConfigurationIsValid do startup).
        Assert.Equal("mapperly", new AppOptions().Mapper);
        Assert.Equal("mapperly", factory.Services.GetRequiredService<IProductMapping>().Name);
        Assert.NotNull(factory.Services.GetService<IConfigurationProvider>());
    }
}

/// <summary><c>App:Mapper</c> com um valor desconhecido derruba o startup com uma mensagem clara.</summary>
public sealed class InvalidMapperSelectionTests
{
    private sealed class InvalidMapperFactory : ApiFactory
    {
        public override string Mapper => "xyz";
    }

    [Fact]
    public void Unknown_mapper_fails_at_startup()
    {
        using var factory = new InvalidMapperFactory();

        var exception = Record.Exception(() => factory.CreateClient(new WebApplicationFactoryClientOptions()));

        Assert.NotNull(exception);
        Assert.Contains("App:Mapper inválido: 'xyz'", exception.ToString());
    }
}
