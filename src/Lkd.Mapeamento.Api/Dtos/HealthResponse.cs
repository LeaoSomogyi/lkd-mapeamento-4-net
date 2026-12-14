namespace Lkd.Mapeamento.Api.Dtos;

/// <summary><c>{"status":"UP","stack":"aspnetcore-10"}</c> — o repo Java devolve <c>"spring-boot-4"</c>.</summary>
public sealed record HealthResponse(string Status, string Stack);
