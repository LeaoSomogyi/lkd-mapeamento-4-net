namespace Lkd.Mapeamento.Api.Configuration;

/// <summary>
/// Seção <c>App</c> do appsettings. Sobrescrevível por variável de ambiente: <c>App__ApiKey</c>, <c>App__Mapper</c>,
/// <c>App__ValidateMappings</c>.
/// </summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    public string ApiKey { get; set; } = "lkd-demo-key";

    /// <summary>
    /// <c>mapperly</c> (padrão: código gerado na compilação, o par do MapStruct) ou <c>automapper</c> (comparação).
    /// Lido no registro (<c>AddLkdMapping</c>).
    /// </summary>
    public string Mapper { get; set; } = "mapperly";

    /// <summary>
    /// Chama <c>AssertConfigurationIsValid()</c> do AutoMapper no startup (peça 5). Padrão: <c>true</c>. Vale nos dois
    /// modos: o AutoMapper fica registrado sempre (o Mapperly já valida no build, com o RMG012 como erro).
    /// </summary>
    public bool ValidateMappings { get; set; } = true;
}

/// <summary>Chaves de configuração lidas antes do container existir (no <c>Program.cs</c>).</summary>
public static class AppOptionsKeys
{
    public const string ValidateMappings = "App:ValidateMappings";
}
