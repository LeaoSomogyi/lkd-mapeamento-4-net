using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.Mapeamento.Api.Controllers;

/// <summary>
/// Health check simples via controller, para paridade com o repo Java
/// (<c>{"status":"UP","stack":"aspnetcore-10","mapper":"automapper"}</c>). O <c>stack</c> nomeia o arquivo de resultado
/// do k6; o <c>mapper</c> diz qual implementação de <see cref="IProductMapping"/> está ativa (<c>App:Mapper</c>).
/// </summary>
[ApiController]
[Route("health")]
public sealed class HealthController(IProductMapping mapping) : ControllerBase
{
    public const string Stack = "aspnetcore-10";

    [HttpGet]
    public ActionResult<HealthResponse> Get() => Ok(new HealthResponse("UP", Stack, mapping.Name));
}
