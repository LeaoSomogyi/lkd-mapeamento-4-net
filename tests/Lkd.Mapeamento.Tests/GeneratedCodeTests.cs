using System.CodeDom.Compiler;
using System.Reflection;
using Lkd.Mapeamento.Api.Dtos;
using Lkd.Mapeamento.Api.Mapping.Mapperly;

namespace Lkd.Mapeamento.Tests;

/// <summary>
/// Peça 5, lado Mapperly (baseline) — o mapper é CÓDIGO COMUM gerado em tempo de compilação: métodos estáticos marcados com
/// <c>[GeneratedCode("Riok.Mapperly", ...)]</c>, sem reflection, sem <c>System.Reflection.Emit</c>, sem expressões
/// compiladas em runtime. Para LER o código: <c>EmitCompilerGeneratedFiles=true</c> no .csproj da API grava os
/// <c>.g.cs</c> em <c>src/Lkd.Mapeamento.Api/obj/&lt;Configuration&gt;/net10.0/generated/Riok.Mapperly/Riok.Mapperly.MapperGenerator/</c>.
/// </summary>
/// <remarks>
/// O "build quebra se faltar origem" (RMG012 como erro) não dá para testar aqui dentro: um teste que não compila
/// não roda. Ele está documentado no README ("Quebre o build de propósito") com o passo a passo.
/// </remarks>
public sealed class GeneratedCodeTests
{
    public static TheoryData<Type, string> GeneratedMethods => new()
    {
        { typeof(ProductMapper), nameof(ProductMapper.ToResponse) },
        { typeof(ProductMapper), nameof(ProductMapper.ToCard) },
        { typeof(ProductMapper), nameof(ProductMapper.ToLabel) },
        { typeof(ProductMapper), nameof(ProductMapper.ProjectToCard) },
        { typeof(ProductMapper), nameof(ProductMapper.ToEntity) },
        { typeof(ProductPatchMapper), nameof(ProductPatchMapper.ApplyPatch) },
        { typeof(CatalogEntryMapper), nameof(CatalogEntryMapper.ToView) },
    };

    [Theory]
    [MemberData(nameof(GeneratedMethods))]
    public void Mapping_methods_are_static_and_generated_by_mapperly(Type mapper, string methodName)
    {
        var method = mapper.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);

        Assert.NotNull(method);
        Assert.True(method.IsStatic);
        var generated = method.GetCustomAttribute<GeneratedCodeAttribute>();
        Assert.NotNull(generated);
        Assert.Equal("Riok.Mapperly", generated.Tool);
    }

    [Fact]
    public void Mappers_are_static_classes_not_services()
    {
        // static class = abstract + sealed no IL. Nada para registrar no container.
        foreach (var mapper in new[] { typeof(ProductMapper), typeof(ProductPatchMapper), typeof(CatalogEntryMapper) })
        {
            Assert.True(mapper.IsAbstract && mapper.IsSealed, mapper.Name);
        }
    }

    [Fact]
    public void Mapperly_is_not_a_runtime_dependency_but_AutoMapper_is()
    {
        // Os atributos do Mapperly têm [Conditional]: somem do IL. E o pacote entra com ExcludeAssets="runtime".
        // Resultado: o assembly da API nem referencia o Riok.Mapperly. Já o AutoMapper É o mapper em runtime
        // (configuração, planos compilados, IMapper): ele aparece nas referências.
        var references = typeof(ProductMapper).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToList();

        Assert.DoesNotContain(references, name => name.StartsWith("Riok.Mapperly", StringComparison.Ordinal));
        Assert.Contains("AutoMapper", references);
    }

    [Fact]
    public void Generated_mapper_is_plain_code_that_runs_without_any_setup()
    {
        // Sem "configuração" nem "profile" para inicializar (o AutoMapper precisa de um MapperConfiguration).
        var label = ProductMapper.ToLabel(new Lkd.Mapeamento.Api.Domain.Product { Sku = "X-1", Name = "Mouse", Price = 59.00m });

        Assert.Equal(new ProductLabel { Sku = "X-1", Text = "X-1 | Mouse | 59.00" }, label);
    }
}
