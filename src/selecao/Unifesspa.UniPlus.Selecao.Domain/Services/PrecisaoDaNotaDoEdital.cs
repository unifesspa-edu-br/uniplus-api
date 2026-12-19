namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record PrecisaoDaNotaDoEdital(RegraDeArredondamentoDaNota Regra, int Casas)
{
    public static PrecisaoDaNotaDoEdital MaisPrecisaDoSistema { get; } = new(RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco, NotaFinal.Escala);

    public static PrecisaoDaNotaDoEdital DaOuMaisPrecisa(ConfiguracaoClassificacao? classificacao) =>
        Da(classificacao) ?? MaisPrecisaDoSistema;

    public static PrecisaoDaNotaDoEdital? Da(ConfiguracaoClassificacao? classificacao)
    {
        if (classificacao?.RegraArredondamento is not { } referencia
            || classificacao.CasasArredondamento is not int casas
            || casas < 0 || casas > NotaFinal.Escala
            || !CatalogoDe<RegraDeArredondamentoDaNota>.TentarObter(referencia.Codigo, out RegraDeArredondamentoDaNota regra))
        {
            return null;
        }

        return new(regra, casas);
    }

    public decimal Cortar(MediaPonderada media) => CorteDaNota.NaPrecisao(media, Regra, Casas);
}
