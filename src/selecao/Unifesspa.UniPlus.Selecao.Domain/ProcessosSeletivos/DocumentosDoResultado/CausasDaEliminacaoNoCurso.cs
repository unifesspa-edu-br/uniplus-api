namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Por que a pessoa foi eliminada no curso, pelas causas que o cálculo apurou. Usada quando não há motivo de parecer.</summary>
/// <param name="Causas">O texto de cada causa, sem repetição e na ordem em que se mostram.</param>
public sealed record CausasDaEliminacaoNoCurso(IReadOnlyList<string> Causas) : ExplicacaoDaEliminacao
{
    /// <summary>Sem as causas, que não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => "Causas da eliminação no curso";

    /// <param name="participacao">A participação de quem foi eliminado no curso, com as edições carregadas.</param>
    /// <param name="avaliacao">A avaliação da versão publicada que o cálculo usou.</param>
    /// <exception cref="ArgumentException">Nenhuma edição tem causa, ou a avaliação não tem a regra de alguma.</exception>
    internal static CausasDaEliminacaoNoCurso Da(ParticipacaoNoCalculo participacao, AvaliacaoDeclarada avaliacao)
    {
        bool temResultado = participacao.Edicoes.Any(static edicao => edicao.Situacao != SituacaoDaEdicaoComparada.SemResultado);
        (CausaDaEliminacao Causa, EdicaoComparadaNaNota Edicao)[] porEdicao = participacao.Edicoes.SelectMany(edicao => CausasDaEdicao(edicao, avaliacao, temResultado)
            .Select(causa => (Causa: causa, Edicao: edicao))).ToArray();
        if (porEdicao.Length == 0)
            porEdicao = [.. participacao.Edicoes.SelectMany(edicao => CausaDaEliminacao.Da(edicao).Select(causa => (Causa: causa, Edicao: edicao)))];
        string[] causas = [.. CausaDaEliminacao.NaOrdemDeApresentacao(porEdicao.Select(static item => item.Causa), avaliacao)
            .SelectMany(causa => porEdicao.Where(item => item.Causa == causa)
                .Select(item => FrasesDaCausaNaLista.De(causa, avaliacao, item.Edicao)))
            .Distinct(StringComparer.Ordinal)];
        return causas.Length > 0
            ? new(causas)
            : throw new ArgumentException($"A inscrição {participacao.InscricaoId} foi eliminada num curso sem regra registrada.", nameof(participacao));
    }

    private static IEnumerable<CausaDaEliminacao> CausasDaEdicao(EdicaoComparadaNaNota edicao, AvaliacaoDeclarada avaliacao, bool temResultado)
    {
        IReadOnlyList<CausaDaEliminacao> causas = CausaDaEliminacao.Da(edicao);
        if (edicao.Situacao == SituacaoDaEdicaoComparada.SemResultado && temResultado)
            return [];
        bool falta = causas.Any(causa => causa.PosicaoDaRegra is { } posicao
            && CausaDaEliminacao.ParametrosDaRegra(posicao, avaliacao) is ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem);
        bool corteRedacao = causas.Any(causa => EhCorteDaRedacao(causa, avaliacao));
        CausaDaEliminacao[] visiveis = [.. causas.Where(causa => Mostrar(causa, edicao, avaliacao, falta, corteRedacao))];
        return visiveis.Length == 0 ? causas : visiveis;
    }

    private static bool Mostrar(CausaDaEliminacao causa, EdicaoComparadaNaNota edicao, AvaliacaoDeclarada avaliacao, bool falta, bool corteRedacao)
    {
        if (causa.PosicaoDaRegra is not { } posicao || edicao.NotasDasAreas is null)
            return true;
        ParametrosRegraEliminacao regra = CausaDaEliminacao.ParametrosDaRegra(posicao, avaliacao);
        IReadOnlyList<AreaDaAvaliacao> areas = edicao.NotasDasAreas.PorArea();
        if (falta && regra is ParametrosEliminacaoPorCorteEmAreaDoEnem corte)
            return areas.Any(area => area.AreaCodigo == corte.AreaCodigo && area.Situacao == SituacaoDaProvaNoEnem.Presente);
        if (regra is ParametrosEliminacaoPorZeroEmAreaDoEnem && (falta || corteRedacao))
            return areas.Any(area => area.Nota == 0 && area.Situacao == SituacaoDaProvaNoEnem.Presente
                && (area.AreaCodigo != AreaDoEnem.Redacao || !corteRedacao));
        return true;
    }

    private static bool EhCorteDaRedacao(CausaDaEliminacao causa, AvaliacaoDeclarada avaliacao) =>
        causa.PosicaoDaRegra is { } posicao && CausaDaEliminacao.ParametrosDaRegra(posicao, avaliacao)
            is ParametrosEliminacaoPorCorteEmAreaDoEnem { AreaCodigo: AreaDoEnem.Redacao };
}
