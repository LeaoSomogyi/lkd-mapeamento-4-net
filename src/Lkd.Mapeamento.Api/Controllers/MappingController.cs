using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.Mapeamento.Api.Controllers;

/// <summary>
/// Peça 1 — <c>GET /api/mapping/showcase</c>: um objeto rico mapeado pelo <c>CatalogEntryMapper</c> gerado
/// (renomear, achatar, enum → enum, data → texto, lista aninhada, campo calculado, campo ignorado). Sem Mongo.
/// </summary>
[ApiController]
[Route("api/mapping")]
public sealed class MappingController(CatalogService catalogService) : ControllerBase
{
    [HttpGet("showcase")]
    public ActionResult<CatalogEntryView> Showcase() => Ok(catalogService.GetShowcase());
}
