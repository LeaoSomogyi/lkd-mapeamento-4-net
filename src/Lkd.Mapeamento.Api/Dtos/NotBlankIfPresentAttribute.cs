using System.ComponentModel.DataAnnotations;

namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// Peça 4 — "se veio, não pode ser em branco". <c>null</c> (ausente) é VÁLIDO; <c>""</c> e <c>"   "</c> são inválidos.
/// </summary>
/// <remarks>
/// <para>
/// PEGADINHA: <see cref="RegularExpressionAttribute"/> sozinho NÃO serve. Ele considera <c>null</c> E string vazia
/// válidos (só aplica a regex em string não vazia), então <c>{"name":""}</c> passaria. O <see cref="RequiredAttribute"/>
/// também não serve: ele rejeita o <c>null</c>, que no PATCH significa "não mexa".
/// </para>
/// <para>No Java: <c>@Pattern(regexp = "(?s).*\\S.*")</c> — lá o <c>@Pattern</c> valida a string vazia (e o <c>null</c> passa).</para>
/// </remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter, AllowMultiple = false)]
public sealed class NotBlankIfPresentAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) => value switch
    {
        null => true,
        string text => !string.IsNullOrWhiteSpace(text),
        _ => true,
    };
}
