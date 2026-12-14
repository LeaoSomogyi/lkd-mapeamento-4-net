using System.ComponentModel.DataAnnotations;

namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// Peça 4 — corpo do <c>PATCH /api/products/{id}</c>. Tudo opcional: ausente <b>ou <c>null</c></b> = mantém o valor atual.
/// </summary>
/// <remarks>
/// <para>
/// NÃO é JSON Merge Patch (RFC 7396): lá <c>null</c> significa "apague o campo". Aqui <c>null</c> é ignorado, e quem
/// garante isso é o mapper gerado (<c>ProductPatchMapper.ApplyPatch</c>, com <c>AllowNullPropertyAssignment = false</c>).
/// </para>
/// <para>
/// A validação só olha o que veio (mensagens IDÊNTICAS às do <c>ProductPatch.java</c>). <c>[Range]</c> com
/// <c>decimal?</c>/<c>int?</c> já ignora <c>null</c>; para string o atributo é nosso (<see cref="NotBlankIfPresentAttribute"/>).
/// </para>
/// </remarks>
public sealed class ProductPatch
{
    [NotBlankIfPresent(ErrorMessage = "name must not be blank")]
    public string? Name { get; init; }

    [NotBlankIfPresent(ErrorMessage = "sku must not be blank")]
    public string? Sku { get; init; }

    [Range(0d, double.MaxValue, MinimumIsExclusive = true, ErrorMessage = "price must be greater than 0")]
    public decimal? Price { get; init; }

    [Range(0, int.MaxValue, ErrorMessage = "stock must be greater than or equal to 0")]
    public int? Stock { get; init; }
}
