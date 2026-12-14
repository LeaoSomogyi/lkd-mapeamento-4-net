using System.Collections.Frozen;
using System.ComponentModel;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping;
using Lkd.Mapeamento.Api.Services;
using Lkd.Mapeamento.Api.Web;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.Mapeamento.Api.Controllers;

/// <summary>
/// CRUD do catálogo + peça 2 (<c>?shape=</c>, conversão escolhida em runtime), peça 3 (<c>/cards</c>, projeção no
/// banco) e peça 4 (<c>PATCH</c>). Leitura é pública; escrita exige <c>X-Api-Key</c> (<see cref="RequireApiKeyAttribute"/>).
/// </summary>
/// <remarks>
/// A rota LITERAL <c>cards</c> tem precedência sobre <c>{id}</c> no roteamento por atributos (segmento literal ganha
/// de parâmetro), independentemente da ordem dos métodos.
/// </remarks>
[ApiController]
[Route("api/products")]
public sealed class ProductsController(IProductService productService, IProductMapping mapping) : ControllerBase
{
    private const string ShapeParameter = "shape";
    private const string ShapeDescription =
        "Forma da resposta, escolhida em runtime: detail (padrão: o produto completo), card ({id, title, price}) "
        + "ou label ({sku, text}). Qualquer outro valor (inclusive vazio) devolve 400.";
    private const string LimitDescription = "Quantidade máxima (padrão 100; ajustado ao intervalo [1, 1000]). Ordem por _id.";

    /// <summary>
    /// Peça 2 — shape → tipo de destino. É o MESMO papel do <c>Map&lt;String, Class&lt;?&gt;&gt; SHAPES</c> do
    /// controller Java. Comparação exata e sensível a maiúsculas (<see cref="StringComparer.Ordinal"/>).
    /// </summary>
    public static readonly FrozenDictionary<string, Type> Shapes = new Dictionary<string, Type>(StringComparer.Ordinal)
    {
        ["card"] = typeof(ProductCard),
        ["detail"] = typeof(ProductResponse),
        ["label"] = typeof(ProductLabel),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Os shapes em ordem alfabética (mensagem de erro e extension <c>allowed</c>, iguais ao Java).</summary>
    public static readonly string[] AllowedShapes = Shapes.Keys.Order(StringComparer.Ordinal).ToArray();

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var products = await productService.GetAllAsync(cancellationToken);
        return Ok(products);
    }

    /// <summary>
    /// Peça 3 — <c>[{"id","title","price"}]</c>, ordenado por <c>_id</c>. A projeção acontece NO MONGO, a partir do
    /// <c>ProjectTo&lt;ProductCard&gt;</c> do AutoMapper (ou do <c>ProjectToCard</c> gerado pelo Mapperly).
    /// </summary>
    [HttpGet("cards")]
    public async Task<ActionResult<IReadOnlyList<ProductCard>>> GetCards(
        [FromQuery, Description(LimitDescription)] int? limit,
        CancellationToken cancellationToken)
    {
        var cards = await productService.GetCardsAsync(limit, cancellationToken);
        return Ok(cards);
    }

    /// <summary>
    /// Produto por id. Sem <c>shape</c>: o <see cref="ProductResponse"/> pelo caminho tipado de sempre. Com
    /// <c>shape</c>: o tipo de destino é escolhido em RUNTIME: <c>IMapper.Map(product, typeof(Product), shapeType)</c> no
    /// AutoMapper (pronto, como o <c>conversionService.convert(product, SHAPES.get(shape))</c> do Spring) ou o
    /// <c>MapperRegistry</c> à mão no modo Mapperly (o padrão).
    /// </summary>
    /// <remarks>
    /// O shape é validado ANTES de buscar o produto: <c>?shape=xml</c> de um id inexistente é 400, não 404.
    /// <para>
    /// PEGADINHA: o model binding converte <c>?shape=</c> (vazio) em <c>null</c> (<c>ConvertEmptyStringToNull</c>), o que
    /// faria o vazio cair no padrão <c>detail</c>. O contrato diz que vazio é 400, então olhamos a query string crua.
    /// </para>
    /// </remarks>
    [HttpGet("{id}")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(
        string id,
        [FromQuery(Name = ShapeParameter), Description(ShapeDescription)] string? shape,
        CancellationToken cancellationToken)
    {
        var requested = shape ?? (Request.Query.ContainsKey(ShapeParameter) ? string.Empty : null);

        if (requested is null)
        {
            return Ok(await productService.GetByIdAsync(id, cancellationToken));
        }

        if (!Shapes.TryGetValue(requested, out var shapeType))
        {
            return UnknownShape(requested);
        }

        var product = await productService.FindAsync(id, cancellationToken);
        return Ok(mapping.ToShape(product, shapeType));
    }

    [HttpPost]
    [RequireApiKey]
    // Só documentação: sem isto o OpenAPI anuncia "200" (ele lê a assinatura, não o corpo do método).
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ProductResponse>> Create(
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var created = await productService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    [RequireApiKey]
    public async Task<ActionResult<ProductResponse>> Update(
        string id,
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await productService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    /// <summary>
    /// Peça 4 — atualização parcial. Ausente ou <c>null</c> = mantém. Ordem: 400 de validação → 401 → 404
    /// (no .NET o <c>ModelStateInvalidFilter</c> roda antes do filtro da API key; no Java é 401 → 400 → 404).
    /// </summary>
    [HttpPatch("{id}")]
    [RequireApiKey]
    public async Task<ActionResult<ProductResponse>> Patch(
        string id,
        [FromBody] ProductPatch patch,
        CancellationToken cancellationToken)
    {
        var patched = await productService.PatchAsync(id, patch, cancellationToken);
        return Ok(patched);
    }

    [HttpDelete("{id}")]
    [RequireApiKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await productService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// 400 "Unknown shape" com a lista de shapes aceitos (extension <c>allowed</c>). O <see cref="ProblemDetailsFactory"/>
    /// aplica o <c>CustomizeProblemDetails</c> da aplicação (<c>instance</c> e <c>correlationId</c>).
    /// </summary>
    private ObjectResult UnknownShape(string shape)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(
            HttpContext,
            statusCode: StatusCodes.Status400BadRequest,
            title: "Unknown shape",
            type: ProblemTypes.BadRequest,
            detail: $"Shape '{shape}' is not supported. Use one of: {string.Join(", ", AllowedShapes)}.");

        problem.Extensions["allowed"] = AllowedShapes;

        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { "application/problem+json" },
        };
    }
}
