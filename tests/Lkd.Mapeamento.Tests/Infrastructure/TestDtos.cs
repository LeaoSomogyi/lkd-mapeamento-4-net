using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Lkd.Mapeamento.Tests.Infrastructure;

// DTOs do lado do "cliente" — propositalmente independentes dos DTOs da API,
// para que os testes validem o CONTRATO JSON e não a classe C#.

public sealed record ProductDto(string Id, string Name, string Sku, decimal Price, int Stock, DateTime CreatedAt);

public sealed record HealthDto(string Status, string Stack, string Mapper);

public static class TestJson
{
    /// <summary>Corpo JSON CRU (o teste controla cada byte: null explícito, campos ausentes).</summary>
    public static StringContent Body(string json)
    {
        var content = new StringContent(json, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return content;
    }

    /// <summary>As chaves de um objeto JSON, em ordem alfabética (como o <c>keys</c> do jq).</summary>
    public static string[] Keys(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();

    /// <summary>O texto CRU de um número (para conferir a escala: <c>199.90</c> e não <c>199.9</c>).</summary>
    public static string Raw(JsonElement element, string property) => element.GetProperty(property).GetRawText();
}
