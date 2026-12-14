using System.Net;
using System.Text.Json;
using Lkd.Mapeamento.Api.Services;
using Lkd.Mapeamento.Tests.Infrastructure;
using static Lkd.Mapeamento.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.Mapeamento.Tests;

/// <summary>Peça 6 — <c>/api/diagnostics/memory</c>, <c>/api/diagnostics/mapping-cost</c> e o <c>/health</c> com <c>mapper</c>.</summary>
public abstract class DiagnosticsHttpTests<TFactory>(TFactory factory) : IClassFixture<TFactory>
    where TFactory : ApiFactory
{
    [Fact]
    public async Task Health_says_which_mapper_is_active()
    {
        var raw = await factory.CreateClient().GetStringAsync("/health");

        Assert.Equal($$"""{"status":"UP","stack":"aspnetcore-10","mapper":"{{factory.Mapper}}"}""", raw);
    }

    [Fact]
    public async Task Memory_has_the_contract_fields_as_integers()
    {
        var json = await ReadJson(await factory.CreateClient().GetAsync("/api/diagnostics/memory"));

        Assert.Equal(
            new[] { "gcCount", "heapCommittedBytes", "heapUsedBytes", "mapper", "peakRssBytes", "rssBytes", "stack", "totalAllocatedBytes", "uptimeMs" },
            TestJson.Keys(json));
        Assert.Equal("aspnetcore-10", json.GetProperty("stack").GetString());
        Assert.Equal(factory.Mapper, json.GetProperty("mapper").GetString());

        foreach (var name in new[] { "rssBytes", "peakRssBytes", "heapUsedBytes", "heapCommittedBytes", "totalAllocatedBytes", "gcCount", "uptimeMs" })
        {
            var value = json.GetProperty(name);
            Assert.Equal(JsonValueKind.Number, value.ValueKind);
            Assert.True(value.TryGetInt64(out var number) && number >= 0, $"{name} = {value.GetRawText()}");
        }

        Assert.True(json.GetProperty("heapUsedBytes").GetInt64() > 0);
        Assert.True(json.GetProperty("totalAllocatedBytes").GetInt64() > 0);
        Assert.True(json.GetProperty("peakRssBytes").GetInt64() >= json.GetProperty("rssBytes").GetInt64());
        if (File.Exists("/proc/self/status"))
        {
            Assert.True(json.GetProperty("rssBytes").GetInt64() > 0, "no Linux o RSS vem do /proc/self/status");
        }
    }

    [Fact]
    public async Task Mapping_cost_maps_the_showcase_n_times()
    {
        var json = await ReadJson(await factory.CreateClient().GetAsync("/api/diagnostics/mapping-cost?iterations=1000"));

        Assert.Equal(new[] { "bytesPerOp", "checksum", "iterations", "mapper", "nsPerOp" }, TestJson.Keys(json));
        Assert.Equal(factory.Mapper, json.GetProperty("mapper").GetString());
        Assert.Equal(1000, json.GetProperty("iterations").GetInt32());
        Assert.Equal(7000, json.GetProperty("checksum").GetInt64()); // totalStock 7 × 1000
        Assert.True(json.GetProperty("bytesPerOp").GetDouble() > 0);
        Assert.True(json.GetProperty("nsPerOp").GetDouble() > 0);
    }

    [Theory]
    [InlineData("?iterations=0", 1, 7L)]      // ajustado para 1
    [InlineData("?iterations=-5", 1, 7L)]
    [InlineData("", 10_000, 70_000L)]         // padrão
    public async Task Mapping_cost_iterations_are_clamped(string query, int iterations, long checksum)
    {
        var json = await ReadJson(await factory.CreateClient().GetAsync($"/api/diagnostics/mapping-cost{query}"));

        Assert.Equal(iterations, json.GetProperty("iterations").GetInt32());
        Assert.Equal(checksum, json.GetProperty("checksum").GetInt64());
    }

    [Fact]
    public async Task Non_numeric_iterations_is_a_validation_error()
    {
        var response = await factory.CreateClient().GetAsync("/api/diagnostics/mapping-cost?iterations=muitas");

        await AssertProblem(response, HttpStatusCode.BadRequest);
    }
}

public sealed class MapperlyDiagnosticsTests(ApiFactory factory) : DiagnosticsHttpTests<ApiFactory>(factory);

public sealed class AutoMapperDiagnosticsTests(AutoMapperApiFactory factory) : DiagnosticsHttpTests<AutoMapperApiFactory>(factory);

/// <summary>A leitura do <c>/proc/self/status</c>, sem HTTP.</summary>
public sealed class MemoryDiagnosticsTests
{
    [Theory]
    [InlineData("VmRSS:\t  123456 kB", 123456L * 1024)]
    [InlineData("VmHWM:      42 kB", 42L * 1024)]
    [InlineData("VmRSS:", 0L)]
    public void Parses_kilobytes_lines(string line, long expected)
    {
        Assert.Equal(expected, MemoryDiagnostics.ParseKiloBytes(line));
    }

    [Fact]
    public void Missing_proc_file_means_zero()
    {
        Assert.Equal((0L, 0L), MemoryDiagnostics.ReadProcStatus("/caminho/que/nao/existe/status"));
    }

    [Fact]
    public void Reads_rss_and_peak_from_a_status_file()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(path, new[] { "Name:\tdotnet", "VmHWM:\t  2048 kB", "VmRSS:\t  1024 kB", "Threads:\t20" });

            Assert.Equal((1024L * 1024, 2048L * 1024), MemoryDiagnostics.ReadProcStatus(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
