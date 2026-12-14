using System.Runtime;
using AutoMapper;
using Lkd.Mapeamento.Api.Configuration;
using Lkd.Mapeamento.Api.Repositories;
using Lkd.Mapeamento.Api.Services;
using Lkd.Mapeamento.Api.Web;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

var builder = WebApplication.CreateBuilder(args);

// O container valida o grafo no startup em todos os ambientes (lição do post #2).
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

// Logging: IncludeScopes = true faz o "CorrelationId:..." aberto pelo CorrelationIdMiddleware
// (logger.BeginScope) aparecer em TODA linha de log da requisição — o equivalente do %X{...} do MDC.
builder.Logging.AddSimpleConsole(options =>
{
    options.IncludeScopes = true;
    options.SingleLine = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z' ";
});

builder.Services
    .AddControllers(options =>
    {
        // Filtro GLOBAL do MVC; só cobra a chave onde houver [RequireApiKey] (igual aos posts anteriores).
        options.Filters.AddService<ApiKeyFilter>();

        // Erros de validação com o nome JSON da propriedade ("name") e não o C# ("Name").
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
    })
    // Acentos sem escape + enum como "LOW_STOCK" (Configuration/JsonConfiguration.cs).
    .AddLkdJson();
builder.Services.AddScoped<ApiKeyFilter>();

// ProblemDetails (RFC 9457) para tudo: exceções, 401 e 400.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsCustomization.Apply);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.Configure<AppOptions>(builder.Configuration.GetSection(AppOptions.SectionName));

// OpenAPI nativo (Microsoft.AspNetCore.OpenApi): título, esquema ApiKey e exemplos via transformers.
builder.Services.AddLkdOpenApi();

// Mappers: o AutoMapper é registrado SEMPRE (IConfigurationProvider singleton) e App:Mapper escolhe quem implementa
// IProductMapping: "mapperly" (padrão, código gerado no build) ou "automapper" (comparação, expressões em runtime).
builder.Services.AddLkdMapping(builder.Configuration);

builder.Services.AddMongo(builder.Configuration);                         // IMongoClient / IMongoDatabase (singleton)
builder.Services.AddScoped<IProductRepository, MongoProductRepository>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddSingleton<MemoryDiagnostics>();                       // peça 6

var app = builder.Build();

// Peça 5, lado AutoMapper (à mão): o MapStruct e o Mapperly fazem isso no build (javac / Roslyn com o RMG012 como erro);
// o AutoMapper, ou você chama, ou descobre em produção. Roda SÓ no modo automapper: no modo mapperly ninguém resolve
// o IMapper, então a configuração do AutoMapper nem é montada e o RSS do Mapperly fica "puro" (peça 6). A validação
// dos profiles nos dois modos fica com o teste AutoMapperConfigurationTests.
// AssertConfigurationIsValid percorre TODOS os CreateMap e lança AutoMapperConfigurationException se algum membro do
// destino ficou sem origem (ou um construtor não pode ser preenchido). Desligável com App__ValidateMappings=false.
var activeMapper = app.Services.GetRequiredService<Lkd.Mapeamento.Api.Mapping.IProductMapping>().Name;
if (activeMapper == "automapper" && app.Configuration.GetValue(AppOptionsKeys.ValidateMappings, true))
{
    app.Services.GetRequiredService<IMapper>().ConfigurationProvider.AssertConfigurationIsValid();
}

// Peça 6: o que o runtime decidiu sobre memória (com mem_limit: 1g no compose). O README cita esses números.
var gcInfo = GC.GetGCMemoryInfo();
app.Logger.LogInformation(
    "Memória: heap máximo disponível {MaxHeapMiB} MiB (TotalAvailableMemoryBytes), Server GC {IsServerGC}, " +
    "modo de latência {LatencyMode}, mapper {Mapper}",
    gcInfo.TotalAvailableMemoryBytes / (1024 * 1024),
    GCSettings.IsServerGC,
    GCSettings.LatencyMode,
    activeMapper);

// PIPELINE: a ordem de registro é a ordem de execução (tema do post #1).
app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();

// Swagger UI em /swagger (só arquivos estáticos). Habilitado sempre: é um projeto de estudo.
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "v1");
    options.RoutePrefix = "swagger";
});

app.UseRouting();
app.MapControllers();

// Documento OpenAPI em /openapi/v1.json (endpoint de infraestrutura, não é Minimal API de negócio).
app.MapOpenApi();

app.Run();

/// <summary>
/// Expõe a classe Program (gerada pelos top-level statements) para o
/// <c>WebApplicationFactory&lt;Program&gt;</c> dos testes de integração.
/// </summary>
public partial class Program
{
}
