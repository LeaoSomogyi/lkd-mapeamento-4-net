using System.Net.Mime;
using System.Text.Json.Nodes;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Web;
using Microsoft.OpenApi;

namespace Lkd.Mapeamento.Api.Configuration;

/// <summary>
/// Documento OpenAPI com o gerador NATIVO (<c>Microsoft.AspNetCore.OpenApi</c>). Tudo que no
/// springdoc se resolve com anotações (<c>@SecurityRequirement</c>, <c>@Schema(example)</c>) aqui é
/// feito com <i>transformers</i>: funções que ajustam o documento depois de gerado.
/// (Copiado do post #3, com as lições dos posts #1 a #3 já aplicadas.)
/// </summary>
/// <remarks>
/// O gerador lê os DTOs (não os mappers): o <c>ProductCard</c> aparece com <c>title</c> e o <c>CatalogEntryView</c> com
/// <c>supplierName</c>/<c>totalStock</c>, exatamente como a resposta real. O <c>GET /api/products/{id}</c> documenta o
/// <c>ProductResponse</c> (shape padrão) e descreve os outros shapes no parâmetro <c>shape</c>.
/// </remarks>
public static class OpenApiExtensions
{
    private const string SchemeName = "ApiKey";

    public static IServiceCollection AddLkdOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "lkd-mapeamento-4-net",
                    Version = "v1",
                    Description = "Post #4 da série \"ASP.NET Core vs Spring Boot\": mapeamento de objetos com o AutoMapper 16 "
                        + "(profiles, AssertConfigurationIsValid, IMapper.Map com tipo escolhido em runtime, ProjectTo traduzido "
                        + "para $project no Mongo, PATCH que ignora null) e o Mapperly (source generator) como baseline de memória "
                        + "(App:Mapper=mapperly). Diagnóstico de RAM em /api/diagnostics. "
                        + "Repo irmão (Java/MapStruct): https://github.com/LeaoSomogyi/lkd-mapeamento-4-java",
                };

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Header,
                    Name = ApiKeyFilter.HeaderName,
                    Description = "Chave exigida em POST/PUT/PATCH/DELETE. No Docker Compose: lkd-demo-key.",
                };

                return Task.CompletedTask;
            });

            options.AddOperationTransformer((operation, context, _) =>
            {
                // O MVC anuncia um media type por formatter (text/plain, text/json, application/*+json).
                // Limpamos só o DOCUMENTO: um [Produces("application/json")] resolveria também, mas
                // mudaria o runtime (os ProblemDetails perderiam o application/problem+json).
                KeepOnlyJson(operation.RequestBody?.Content);
                foreach (var response in operation.Responses ?? [])
                {
                    KeepOnlyJson(response.Value.Content);
                }

                if (context.Description.ActionDescriptor.EndpointMetadata.OfType<RequireApiKeyAttribute>().Any())
                {
                    operation.Security ??= [];
                    // PEGADINHA (post #1): sem passar context.Document, a referência não é resolvida e o
                    // JSON sai com "security": [{}] — sem erro nenhum, e o Authorize não envia a chave.
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = [],
                    });
                }

                return Task.CompletedTask;
            });

            options.AddSchemaTransformer((schema, context, _) =>
            {
                // O System.Text.Json "web" aceita número como string ("10"), e o gerador é fiel a
                // isso: type ["integer","string"] + regex. Documentamos o contrato: número.
                // (Só o DOCUMENTO muda; a desserialização continua igual.)
                if (schema.Type is { } type && (type & (JsonSchemaType.Integer | JsonSchemaType.Number)) != 0)
                {
                    schema.Type = type & ~JsonSchemaType.String;
                    schema.Pattern = null;
                }

                if (context.JsonPropertyInfo is { } property && property.DeclaringType == typeof(ProductRequest))
                {
                    // As propriedades são anuláveis no C# só para o [Required] funcionar.
                    schema.Type &= ~JsonSchemaType.Null;
                    // OpenAPI 3.1: "examples" (JSON Schema). O antigo "example" está obsoleto.
                    if (RequestExample(property.Name) is { } example)
                    {
                        schema.Examples = [example];
                    }
                }

                if (context.JsonPropertyInfo is { } patchProperty && patchProperty.DeclaringType == typeof(ProductPatch))
                {
                    // No PATCH o null é permitido (= "não mexa"), então o tipo continua anulável.
                    if (PatchExample(patchProperty.Name) is { } example)
                    {
                        schema.Examples = [example];
                    }
                }

                return Task.CompletedTask;
            });
        });

    private static void KeepOnlyJson(IDictionary<string, OpenApiMediaType>? content)
    {
        if (content is null || !content.ContainsKey(MediaTypeNames.Application.Json))
        {
            return;
        }

        foreach (var mediaType in content.Keys.Where(key => key != MediaTypeNames.Application.Json).ToList())
        {
            content.Remove(mediaType);
        }
    }

    // Mesmos valores do repo Java. O literal decimal preserva a escala: 199.90, não 199.9.
    private static JsonNode? RequestExample(string jsonName) => jsonName switch
    {
        "name" => JsonValue.Create("Teclado"),
        "sku" => JsonValue.Create("KB-001"),
        "price" => JsonValue.Create(199.90m),
        "stock" => JsonValue.Create(10),
        _ => null,
    };

    // PATCH de exemplo: só o preço muda (o Swagger UI monta o corpo com os exemplos; null = "não mexa").
    private static JsonNode? PatchExample(string jsonName) => jsonName switch
    {
        "price" => JsonValue.Create(149.90m),
        _ => null,
    };
}
