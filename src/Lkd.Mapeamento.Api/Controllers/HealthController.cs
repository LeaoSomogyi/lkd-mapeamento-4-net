using Lkd.Mapeamento.Api.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.Mapeamento.Api.Controllers;

/// <summary>
/// Health check simples via controller, para paridade com o repo Java
/// (<c>{"status":"UP","stack":"aspnetcore-10"}</c>). O <c>stack</c> nomeia o arquivo de resultado do k6.
/// </summary>
[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    public const string Stack = "aspnetcore-10";

    [HttpGet]
    public ActionResult<HealthResponse> Get() => Ok(new HealthResponse("UP", Stack));
}
