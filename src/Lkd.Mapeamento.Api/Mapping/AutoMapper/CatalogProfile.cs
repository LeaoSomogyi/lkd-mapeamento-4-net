using System.Globalization;
using AutoMapper;
using Lkd.Mapeamento.Api.Catalog;
using Lkd.Mapeamento.Api.Dtos;

namespace Lkd.Mapeamento.Api.Mapping.AutoMapper;

/// <summary>
/// Peça 1 — o showcase, regra por regra, no AutoMapper. Um <see cref="Profile"/> é só uma lista de <c>CreateMap</c>:
/// nada é gerado no build. No startup, o <c>MapperConfiguration</c> lê estas regras e monta uma árvore de expressão
/// por par de tipos; na primeira chamada de cada par, COMPILA a árvore para um delegate (o "plano de execução"), que fica
/// em memória enquanto o app viver.
/// </summary>
/// <remarks>
/// <para>
/// O <see cref="CatalogEntryView"/> é record POSICIONAL: o AutoMapper o constrói pelo construtor, então as regras
/// são <c>ForCtorParam</c> (e não <c>ForMember</c>). O nome do parâmetro é comparado EXATAMENTE (num record posicional,
/// <c>"Title"</c>, com maiúscula): por isso <c>nameof</c>.
/// </para>
/// <para>
/// O que NÃO aparece aqui: <c>Id</c>, <c>Sku</c>, <c>Price</c>, <c>Variants</c> (mesmo nome) e <c>SupplierName</c>/<c>SupplierCountry</c>
/// (achatamento por CONVENÇÃO: <c>SupplierName</c> = <c>Supplier</c> + <c>Name</c>, vale também para parâmetro de construtor).
/// <c>InternalCode</c> fica de fora sem configuração: a validação do AutoMapper olha só o DESTINO.
/// </para>
/// </remarks>
public sealed class CatalogProfile : Profile
{
    public CatalogProfile()
    {
        CreateMap<CatalogEntry, CatalogEntryView>()
            // renomear: name -> title
            .ForCtorParam(nameof(CatalogEntryView.Title), o => o.MapFrom(s => s.Name))
            // enum -> enum com nomes diferentes: usa o CreateMap<StockStatus, Availability> abaixo
            .ForCtorParam(nameof(CatalogEntryView.Availability), o => o.MapFrom(s => s.Status))
            // data -> texto com formato e cultura EXPLÍCITOS (sem isto: ToString() da cultura corrente)
            .ForCtorParam(nameof(CatalogEntryView.ReleaseDate),
                o => o.MapFrom(s => s.ReleaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))
            // campo calculado
            .ForCtorParam(nameof(CatalogEntryView.TotalStock), o => o.MapFrom(s => s.Variants.Sum(v => v.Stock)));

        // lista aninhada com renomeação: usado para cada item de Variants
        CreateMap<Variant, VariantView>()
            .ForCtorParam(nameof(VariantView.Color), o => o.MapFrom(s => s.ColorName));

        // PEGADINHA: sem isto, o AutoMapper casa enum por NOME e, sem nome igual, pelo VALOR NUMÉRICO
        // (Available=0 -> InStock=0 por acaso; um enum reordenado mapearia errado em silêncio).
        // ConvertUsing recebe uma Expression: um "switch expression" não é permitido em árvore de expressão
        // (CS8514), por isso a tabela fica num método.
        CreateMap<StockStatus, Availability>().ConvertUsing(s => ToAvailability(s));
    }

    public static Availability ToAvailability(StockStatus status) => status switch
    {
        StockStatus.Available => Availability.InStock,
        StockStatus.Low => Availability.LowStock,
        StockStatus.SoldOut => Availability.OutOfStock,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "StockStatus sem par em Availability."),
    };
}
