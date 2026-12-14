namespace Lkd.Mapeamento.Api.Dtos;

/// <summary>
/// Peça 6 — fotografia da memória do processo (<c>GET /api/diagnostics/memory</c>). Mesmos campos e mesma fonte de RSS
/// (<c>/proc/self/status</c>) do repo Java. Todos os números em bytes (ou contagem/ms), inteiros.
/// </summary>
public sealed record MemoryResponse(
    string Stack,
    string Mapper,
    long RssBytes,
    long PeakRssBytes,
    long HeapUsedBytes,
    long HeapCommittedBytes,
    long TotalAllocatedBytes,
    long GcCount,
    long UptimeMs);
