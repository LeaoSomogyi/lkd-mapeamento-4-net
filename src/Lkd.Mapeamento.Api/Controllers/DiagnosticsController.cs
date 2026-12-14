using System.ComponentModel;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.Mapeamento.Api.Controllers;

/// <summary>
/// Peça 6 — consumo de RAM. Sem auth (é um projeto de estudo; num sistema real, isto ficaria atrás de autenticação).
/// O nome do controller vira a tag "Diagnostics" no OpenAPI.
/// </summary>
[ApiController]
[Route("api/diagnostics")]
public sealed class DiagnosticsController(MemoryDiagnostics diagnostics) : ControllerBase
{
    private const string IterationsDescription =
        "Quantas vezes mapear o CatalogEntry do showcase (padrão 10000; ajustado ao intervalo [1, 1000000]).";

    /// <summary>Fotografia da memória do processo: RSS e pico (/proc/self/status), heap, alocação total, coletas.</summary>
    [HttpGet("memory")]
    public ActionResult<MemoryResponse> Memory() => Ok(diagnostics.Snapshot());

    /// <summary>
    /// Custo do mapper isolado: bytes alocados e nanossegundos por mapeamento <c>CatalogEntry → CatalogEntryView</c>.
    /// Síncrono de propósito (o contador de alocação é por thread).
    /// </summary>
    [HttpGet("mapping-cost")]
    public ActionResult<MappingCostResponse> MappingCost(
        [FromQuery, Description(IterationsDescription)] int? iterations) =>
        Ok(diagnostics.MeasureMappingCost(MemoryDiagnostics.ClampIterations(iterations)));
}
