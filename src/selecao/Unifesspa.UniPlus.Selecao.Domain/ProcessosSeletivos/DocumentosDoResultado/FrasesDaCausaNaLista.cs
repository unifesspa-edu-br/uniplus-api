namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using System.Globalization;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class FrasesDaCausaNaLista
{
    internal static string De(CausaDaEliminacao causa, AvaliacaoDeclarada avaliacao, EdicaoComparadaNaNota edicao)
    {
        if (causa.Situacao == SituacaoDaEdicaoComparada.SemResultado)
            return "Notas do ENEM não localizadas para nenhuma das edições informadas na inscrição.";
        ParametrosRegraEliminacao regra = CausaDaEliminacao.ParametrosDaRegra(causa.PosicaoDaRegra!.Value, avaliacao);
        return regra switch
        {
            ParametrosEliminacaoPorCorteEmAreaDoEnem corte => Corte(corte, avaliacao),
            ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem => "Faltou em pelo menos um dia de prova do ENEM.",
            ParametrosEliminacaoPorZeroEmAreaDoEnem => Zero(edicao),
            _ => TextosDaCausaDaEliminacao.De(causa, avaliacao),
        };
    }

    private static string Corte(ParametrosEliminacaoPorCorteEmAreaDoEnem corte, AvaliacaoDeclarada avaliacao)
    {
        string minimo = corte.Minimo.ToString("0.############################", CultureInfo.GetCultureInfo("pt-BR"));
        string area = corte.AreaCodigo == AreaDoEnem.Redacao ? "na Redação" : $"em {avaliacao.NomeDaAreaDoEnem(corte.AreaCodigo)}";
        return $"Obteve pontuação inferior a {minimo} {area} do ENEM.";
    }

    private static string Zero(EdicaoComparadaNaNota edicao)
    {
        bool outraArea = edicao.NotasDasAreas?.PorArea().Any(area => area.AreaCodigo != AreaDoEnem.Redacao
            && area.Nota == 0 && area.Situacao == SituacaoDaProvaNoEnem.Presente) == true;
        bool redacao = edicao.NotasDasAreas?.PorArea().Any(area => area.AreaCodigo == AreaDoEnem.Redacao
            && area.Nota == 0 && area.Situacao == SituacaoDaProvaNoEnem.Presente) == true;
        return redacao && !outraArea ? "Obteve nota zero na Redação do ENEM."
            : "Obteve nota zero em pelo menos uma das quatro áreas temáticas do ENEM.";
    }
}
