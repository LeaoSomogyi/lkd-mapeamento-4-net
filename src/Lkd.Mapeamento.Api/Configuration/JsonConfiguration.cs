using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

namespace Lkd.Mapeamento.Api.Configuration;

/// <summary>
/// O mínimo do System.Text.Json que este post precisa (o post #3 é inteiro sobre isso). Sem a "API estrita" do
/// post #3: propriedade desconhecida é ignorada, que é o padrão do STJ e do Jackson 3.
/// </summary>
public static class JsonConfiguration
{
    /// <summary>
    /// <c>builder.Services.AddControllers().AddLkdJson();</c> — aplica <see cref="Apply"/> às opções do MVC e às opções
    /// "HTTP" (usadas pelo gerador de OpenAPI), para o documento mostrar o enum como string.
    /// </summary>
    public static IMvcBuilder AddLkdJson(this IMvcBuilder mvc)
    {
        mvc.AddJsonOptions(options => Apply(options.JsonSerializerOptions));
        mvc.Services.ConfigureHttpJsonOptions(options => Apply(options.SerializerOptions));
        return mvc;
    }

    public static JsonSerializerOptions Apply(JsonSerializerOptions options)
    {
        // Enum como string UPPER_SNAKE: LowStock -> "LOW_STOCK". SEM isto o STJ escreve o NÚMERO (1).
        // Jackson: padrão (nome da constante Java, que já é LOW_STOCK).
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper));

        // Acentos sem escape ("mecânico" e não "mecânico"). O padrão do STJ escapa TUDO fora do ASCII.
        // Continua escapando < > & ' + (HTML-sensíveis): NÃO usamos UnsafeRelaxedJsonEscaping.
        options.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);

        return options;
    }
}
