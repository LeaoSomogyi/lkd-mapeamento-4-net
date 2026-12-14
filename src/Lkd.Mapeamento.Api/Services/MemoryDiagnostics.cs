using System.Diagnostics;
using System.Globalization;
using Lkd.Mapeamento.Api.Controllers;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping;

namespace Lkd.Mapeamento.Api.Services;

/// <summary>
/// Peça 6 — as medições de memória, com as MESMAS fontes do repo Java (tabela no README, "Consumo de RAM").
/// Singleton, sem estado.
/// </summary>
public sealed class MemoryDiagnostics(IProductMapping mapping)
{
    public const int DefaultIterations = 10_000;
    public const int MaxIterations = 1_000_000;
    public const int MaxWarmup = 1_000;

    private const string ProcStatusPath = "/proc/self/status";

    public static int ClampIterations(int? iterations) => Math.Clamp(iterations ?? DefaultIterations, 1, MaxIterations);

    public MemoryResponse Snapshot()
    {
        var (rss, peakRss) = ReadProcStatus(ProcStatusPath);
        using var process = Process.GetCurrentProcess();

        return new MemoryResponse(
            Stack: HealthController.Stack,
            Mapper: mapping.Name,
            RssBytes: rss,
            PeakRssBytes: peakRss,
            // Bytes vivos no heap AGORA (sem forçar coleta). NÃO usar GCMemoryInfo.HeapSizeBytes: é da última coleta e
            // vale 0 antes da primeira. Java: MemoryMXBean.getHeapMemoryUsage().getUsed().
            HeapUsedBytes: GC.GetTotalMemory(forceFullCollection: false),
            // Memória comprometida pelo GC, medida NA ÚLTIMA COLETA (0 antes da primeira). Java: getCommitted().
            HeapCommittedBytes: GC.GetGCMemoryInfo().TotalCommittedBytes,
            // Total alocado desde o início do processo (não é "em uso"). Java: getTotalThreadAllocatedBytes().
            TotalAllocatedBytes: GC.GetTotalAllocatedBytes(precise: false),
            // Uma coleta gen1/gen2 também incrementa a contagem da gen0: CollectionCount(0) = total de coletas.
            GcCount: GC.CollectionCount(0),
            UptimeMs: (long)(DateTime.UtcNow - process.StartTime.ToUniversalTime()).TotalMilliseconds);
    }

    /// <summary>
    /// Microbenchmark caseiro (NÃO é BenchmarkDotNet): mapeia o <c>CatalogEntry</c> do showcase N vezes NA THREAD DA
    /// REQUISIÇÃO e mede os bytes alocados por essa thread e o tempo. Aquece com min(N, 1000) chamadas não medidas.
    /// </summary>
    /// <remarks>
    /// <c>checksum</c> = soma do <c>totalStock</c> de cada view (7 × N): prova que o trabalho aconteceu e impede o JIT de
    /// eliminar o laço. O método é síncrono de propósito: um <c>await</c> no meio poderia trocar de thread e o contador
    /// <see cref="GC.GetAllocatedBytesForCurrentThread"/> deixaria de valer.
    /// </remarks>
    public MappingCostResponse MeasureMappingCost(int iterations)
    {
        var entry = CatalogService.Sample;

        var warmup = Math.Min(iterations, MaxWarmup);
        long checksum = 0;
        for (var i = 0; i < warmup; i++)
        {
            checksum += mapping.ToView(entry).TotalStock;
        }

        checksum = 0;
        var bytesBefore = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        for (var i = 0; i < iterations; i++)
        {
            checksum += mapping.ToView(entry).TotalStock;
        }

        var elapsedTicks = Stopwatch.GetTimestamp() - start;
        var bytes = GC.GetAllocatedBytesForCurrentThread() - bytesBefore;

        var nanoseconds = elapsedTicks * (1_000_000_000.0 / Stopwatch.Frequency);
        return new MappingCostResponse(
            Mapper: mapping.Name,
            Iterations: iterations,
            BytesPerOp: Math.Round((double)bytes / iterations, 1),
            NsPerOp: Math.Round(nanoseconds / iterations, 1),
            Checksum: checksum);
    }

    /// <summary>
    /// <c>VmRSS</c> (memória residente agora) e <c>VmHWM</c> (pico) de <c>/proc/self/status</c>, em kB × 1024. É a MESMA
    /// fonte do Java (não usamos <c>Environment.WorkingSet</c>, que no Linux lê outro arquivo). Fora do Linux: 0.
    /// </summary>
    public static (long Rss, long PeakRss) ReadProcStatus(string path)
    {
        if (!File.Exists(path))
        {
            return (0, 0);
        }

        long rss = 0, peak = 0;
        foreach (var line in File.ReadLines(path))
        {
            if (line.StartsWith("VmRSS:", StringComparison.Ordinal))
            {
                rss = ParseKiloBytes(line);
            }
            else if (line.StartsWith("VmHWM:", StringComparison.Ordinal))
            {
                peak = ParseKiloBytes(line);
            }
        }

        return (rss, peak);
    }

    /// <summary><c>"VmRSS:\t  123456 kB"</c> → <c>123456 * 1024</c>.</summary>
    public static long ParseKiloBytes(string line)
    {
        var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var kb)
            ? kb * 1024
            : 0;
    }
}
