namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Montagem das versões publicadas, das fases e das etapas dos testes do início das fases, com instantes fixos.</summary>
internal static class VersoesPublicadasDeTeste
{
    internal static readonly DateTimeOffset Vigencia = new(2040, 1, 1, 0, 0, 0, TimeSpan.Zero);

    internal static readonly DateTimeOffset Abertura = new(2040, 3, 10, 0, 0, 0, TimeSpan.Zero);

    internal static readonly DadosDoInicioDasFases SemDados = new([], [], [], [], []);

    internal static FasesDaVersaoPublicada Versao(
        FaseDaVersaoPublicada fase, DateTimeOffset? vigenteAPartirDe = null, DateTimeOffset? substituidaEm = null) =>
        new(Guid.CreateVersion7(), vigenteAPartirDe ?? Vigencia, substituidaEm, [fase]);

    internal static FaseDaVersaoPublicada UmaFase(
        Guid? origem = null, DateTimeOffset? inicio = null, bool coletaInscricao = false, params EtapaDaVersaoPublicada[] etapas) =>
        new(Guid.CreateVersion7(), origem ?? Guid.CreateVersion7(), "FASE", "Fase de teste publicada", null, new JanelaDeTempo(inicio, null), coletaInscricao, etapas);

    /// <summary>A fase com período de início e fim, sem etapas; a identidade de origem pode ser repetida em outra versão.</summary>
    internal static FaseDaVersaoPublicada UmaFaseComPeriodo(
        DateTimeOffset? inicio, DateTimeOffset? fim, Guid? origem = null, Guid? unidadeResponsavelOrigemId = null) =>
        new(Guid.CreateVersion7(), origem ?? Guid.CreateVersion7(), "FASE", "Fase de teste publicada", unidadeResponsavelOrigemId, new JanelaDeTempo(inicio, fim), false, []);

    /// <summary>A versão com as fases na ordem do cronograma publicado.</summary>
    internal static FasesDaVersaoPublicada VersaoComFases(
        IReadOnlyList<FaseDaVersaoPublicada> fases, DateTimeOffset? vigenteAPartirDe = null, DateTimeOffset? substituidaEm = null) =>
        new(Guid.CreateVersion7(), vigenteAPartirDe ?? Vigencia, substituidaEm, fases);

    internal static EtapaDaVersaoPublicada UmaEtapa(DateTimeOffset? inicio = null) =>
        new(Guid.CreateVersion7(), "Etapa", new JanelaDeTempo(inicio, null));

    internal static InicioDasFases Inicio(FasesDaVersaoPublicada[] versoes, DadosDoInicioDasFases dados) => new(versoes, dados);

    internal static AtoPublicadoNoLugar AtoDaFase(Guid tipoFaseOrigemId, DateTimeOffset instante) =>
        new(tipoFaseOrigemId, null, instante);

    internal static AtoPublicadoNoLugar AtoDaEtapa(Guid etapaId, DateTimeOffset instante) =>
        new(null, etapaId, instante);
}
