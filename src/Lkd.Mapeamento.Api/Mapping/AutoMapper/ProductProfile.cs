using System.Globalization;
using AutoMapper;
using Lkd.Mapeamento.Api.Domain;
using Lkd.Mapeamento.Api.Dtos;

namespace Lkd.Mapeamento.Api.Mapping.AutoMapper;

/// <summary>
/// Os mapeamentos do produto no AutoMapper: os três shapes (peça 2), a projeção do card (peça 3), o POST/PUT e o
/// PATCH que ignora <c>null</c> (peça 4).
/// </summary>
public sealed class ProductProfile : Profile
{
    public ProductProfile()
    {
        // detail: tudo com o mesmo nome (record posicional, preenchido pelo construtor).
        CreateMap<Product, ProductResponse>();

        // card: a MESMA regra serve para Map (objeto em memória) e para ProjectTo (consulta no banco -> $project).
        CreateMap<Product, ProductCard>()
            .ForMember(d => d.Title, o => o.MapFrom(s => s.Name));

        // label: o texto vem do produto inteiro. (MapStruct: expression = "java(labelText(product))".)
        CreateMap<Product, ProductLabel>()
            .ForMember(d => d.Text, o => o.MapFrom(s => LabelText(s)));

        // POST/PUT: id e createdAt são responsabilidade do service. Sem os Ignore, o AssertConfigurationIsValid reclama.
        CreateMap<ProductRequest, Product>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.CreatedAt, o => o.Ignore());

        // PATCH: aplica sobre o produto existente (Map(patch, product)) e ignora o que veio null.
        // ForAllMembers devolve void: tem de ser a ÚLTIMA chamada da cadeia. O Ignore de Id/CreatedAt continua valendo.
        // A Condition com TMember = object recebe o valor da ORIGEM ainda como decimal?/int? (null quando ausente).
        // A pegadinha clássica é a Condition POR MEMBRO (ForMember(d => d.Price, o => o.Condition(...))): ali o
        // srcMember já vem convertido para o tipo do destino (decimal) e null vira 0 — o PATCH zeraria o preço.
        // Teste: PatchTests.ApplyPatch_null_decimal_does_not_zero_the_price (roda nos dois mappers).
        CreateMap<ProductPatch, Product>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.CreatedAt, o => o.Ignore())
            .ForAllMembers(o => o.Condition((src, dest, srcMember) => srcMember != null));
    }

    /// <summary><c>"KB-001 | Teclado | 199.90"</c>: <c>InvariantCulture</c> preserva a escala e usa ponto decimal.</summary>
    public static string LabelText(Product product) =>
        $"{product.Sku} | {product.Name} | {product.Price.ToString(CultureInfo.InvariantCulture)}";
}
