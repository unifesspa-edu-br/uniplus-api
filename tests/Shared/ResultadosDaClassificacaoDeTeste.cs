namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Resultados da classificação que os testes gravam, com inscrições que já existem no banco.</summary>
internal static class ResultadosDaClassificacaoDeTeste
{
    internal const int InscricoesDaConcluida = 6;
    internal const int InscricoesDaInterrompida = 3;

    private static readonly Guid CursoA = new("0193d7c0-0000-7000-8000-000000003930");
    private static readonly Guid CursoB = new("0193d7c0-0000-7000-8000-000000003931");
    internal static readonly EliminacaoAtingida Corte = new(
        0, ReferenciaRegra.De("ELIMINACAO_CORTE_EM_AREA", "v1", new string('a', 64)), new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400m));
    internal static readonly EliminacaoAtingida Falta = new(
        1, ReferenciaRegra.De("ELIMINACAO_FALTA_EM_DIA_DE_PROVA_ENEM", "v1", new string('a', 64)), new ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem());

    private static readonly CriterioQueDesempatou PelaMatematica = new(1, "DESEMPATE_MAIOR_NOTA_AREA_ENEM", "v1", AreaDoEnem.Matematica);
    private static readonly CriterioQueDesempatou PelaIdade = new(2, "DESEMPATE_MAIOR_IDADE", "v1", null);
    private static readonly EdicaoDoEnemComparada ComAcrescimo = new(ComResultado(2025), new(805m, 700m, true), []);

    /// <summary>
    /// Quatro pessoas com vaga, a última em vaga remanejada; a quinta na lista de espera; e a sexta eliminada, sem resultado do INEP numa
    /// edição e ausente à Redação na outra. A primeira tem o Fator, a segunda uma edição eliminada, a terceira desempata as edições pela área,
    /// a quarta fica atrás da terceira pela nota de Matemática, e a quinta fica atrás da quarta pela idade.
    /// </summary>
    /// <param name="curso">O curso do cálculo, quando ele precisa estar no edital; nulo para um curso qualquer.</param>
    internal static ClassificacaoConcluida Concluida(Guid[] inscricoes, Guid? curso = null)
    {
        ClassificacaoDaOferta oferta = new(curso ?? CursoA, [.. ParticipacoesDaConcluida(inscricoes)],
            [new("AC", 2, 2, 0, 0, 0, null), new("LI_EP", 1, 1, 0, 0, 0, null), new("LB_Q", 1, 1, 0, 0, 0, null)],
            [new(1, inscricoes[0], "AC", "AC"), new(2, inscricoes[1], "AC", "AC"), new(3, inscricoes[2], "LI_EP", "LI_EP"), new(4, inscricoes[3], "LB_Q", "LI_EP")],
            null);
        ColocacaoNaListaDeEspera primeira = new(1, inscricoes[4], null);
        return new([oferta], [new(curso ?? CursoA, [new("AC", [primeira]), new("LI_EP", [primeira]), new("LB_Q", [])])]);
    }

    /// <summary>
    /// O resultado de <see cref="Concluida"/> com mais pessoas eliminadas: as que vêm depois da sexta têm as mesmas causas dela, menos as
    /// últimas, que foram eliminadas só pela nota da Redação.
    /// </summary>
    internal static ClassificacaoConcluida ComMaisEliminadas(Guid[] inscricoes, int soPelaRedacao = 0, Guid? curso = null)
    {
        ClassificacaoConcluida concluida = Concluida(inscricoes[..InscricoesDaConcluida], curso);
        ClassificacaoDaOferta oferta = concluida.Ofertas.Single();
        int primeiraSoPelaRedacao = inscricoes.Length - soPelaRedacao;
        IEnumerable<ParticipacaoNaClassificacao> eliminadas = inscricoes.Select((inscricao, indice) =>
            indice < primeiraSoPelaRedacao ? EliminadaPorNotaEFalta(inscricao) : EliminadaSoPelaRedacao(inscricao)).Skip(InscricoesDaConcluida);
        return new([oferta with { Participacoes = [.. oferta.Participacoes, .. eliminadas] }], concluida.ListasDeEspera);
    }

    /// <summary>No curso A, as duas primeiras pessoas empatam na única vaga da ampla concorrência; no curso B, a terceira tem a vaga dela.</summary>
    internal static ClassificacaoInterrompidaPorEmpate Interrompida(Guid[] inscricoes) => new(
    [
        new(CursoA, [EmDisputa(inscricoes[0], 1), EmDisputa(inscricoes[1], 2)],
            [new("AC", 1, 0, 0, 1, 0, "AC"), new("LI_EP", 1, 0, 0, 0, 1, null)], [], new VagasEmDisputa("AC", "AC", 1, [inscricoes[0], inscricoes[1]])),
        new(CursoB, [ComNota(inscricoes[2], 1, 600m)], [new("AC", 1, 1, 0, 0, 0, null)], [new(1, inscricoes[2], "AC", "AC")], null),
    ]);

    private static IEnumerable<ParticipacaoNaClassificacao> ParticipacoesDaConcluida(Guid[] inscricoes)
    {
        EdicaoDoEnemComparada desempatada = Valida(2025, 750m);
        yield return new(inscricoes[0], 1, ["AC"], SoUmaValida(ComAcrescimo), ComAcrescimo.Nota, new(1, inscricoes[0], null, null), false);
        yield return new(inscricoes[1], 1, ["AC", "LI_EP"], SoUmaValida(Valida(2025, 800m), EliminadaPeloCorte(2024, 796.1234m)),
            new(800m, 800m, false), new(2, inscricoes[1], null, null), false);
        yield return new(inscricoes[2], 1, ["AC", "LI_EP"],
            new([Valida(2024, 750m), desempatada], new(desempatada, MotivoDaEscolhaDaEdicao.DesempatePorArea, AreaDoEnem.Redacao)),
            new(750m, 750m, false), new(3, inscricoes[2], null, null), false);
        yield return ComNota(inscricoes[3], 4, 750m, PelaMatematica) with { Modalidades = ["AC", "LI_EP"] };
        yield return ComNota(inscricoes[4], 5, 750m, PelaIdade) with { Modalidades = ["AC", "LI_EP"] };
        yield return EliminadaPorNotaEFalta(inscricoes[5]);
    }

    private static ParticipacaoNaClassificacao EliminadaPorNotaEFalta(Guid inscricao) => new(inscricao, 1, ["AC"],
        new([new(ComResultado(2024, faltouARedacao: true), SemOFator(380m), [Corte, Falta]), new(SemResultado(2025), null, [Falta])], null), null, null, false);

    private static ParticipacaoNaClassificacao EliminadaSoPelaRedacao(Guid inscricao) =>
        new(inscricao, 1, ["AC"], new([new(ComResultado(2025), SemOFator(380m), [Corte])], null), null, null, false);

    private static ParticipacaoNaClassificacao ComNota(Guid inscricao, int posicao, decimal nota, CriterioQueDesempatou? desempate = null) =>
        new(inscricao, 1, ["AC"], SoUmaValida(Valida(2025, nota)), SemOFator(nota), new(posicao, inscricao, null, desempate), false);

    private static ParticipacaoNaClassificacao EmDisputa(Guid inscricao, int posicao) =>
        new(inscricao, 1, ["AC"], SoUmaValida(Valida(2025, 700m)), new(700m, 700m, false), new(posicao, inscricao, 1, null), true);

    internal static ResultadoDaEscolhaDaEdicao SoUmaValida(EdicaoDoEnemComparada usada, params EdicaoDoEnemComparada[] demais) =>
        new([.. demais, usada], new(usada, MotivoDaEscolhaDaEdicao.SoUmaEdicaoValida, null));

    internal static EdicaoDoEnemComparada Valida(int ano, decimal valor) => new(ComResultado(ano), SemOFator(valor), []);

    internal static EdicaoDoEnemComparada EliminadaPeloCorte(int ano, decimal valor) => new(ComResultado(ano), SemOFator(valor), [Corte]);

    internal static NotaFinalDaOferta SemOFator(decimal nota) => new(nota, nota, false);

    internal static EdicaoDoEnemNaOferta ComResultado(int ano, bool faltouARedacao = false) => new(
        EdicaoDoEnemDaNota.De($"{ano}"), EvidenciaDoRetornoDoInep.ComResultado(ano), new MediaPonderada(6000m, 10m),
        [.. AreaDoEnem.Todas.Select(area => faltouARedacao && area == AreaDoEnem.Redacao
            ? new AreaDaAvaliacao(area, 0m, SituacaoDaProvaNoEnem.Ausente)
            : new AreaDaAvaliacao(area, 600m, SituacaoDaProvaNoEnem.Presente))]);

    internal static EdicaoDoEnemNaOferta SemResultado(int ano) =>
        new(EdicaoDoEnemDaNota.De($"{ano}"), EvidenciaDoRetornoDoInep.SemResultado(ano), null, []);
}
