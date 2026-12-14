namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// Peça 6 — custo do mapper isolado (<c>GET /api/diagnostics/mapping-cost</c>):
/// <c>{"mapper":"automapper","iterations":1000,"bytesPerOp":123.4,"nsPerOp":456.7,"checksum":7000}</c>.
/// </summary>
public sealed record MappingCostResponse(string Mapper, int Iterations, double BytesPerOp, double NsPerOp, long Checksum);
