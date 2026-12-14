namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// <c>{"status":"UP","stack":"aspnetcore-10","mapper":"automapper"}</c> — o repo Java devolve
/// <c>{"status":"UP","stack":"spring-boot-4","mapper":"mapstruct"}</c>.
/// </summary>
public sealed record HealthResponse(string Status, string Stack, string Mapper);
