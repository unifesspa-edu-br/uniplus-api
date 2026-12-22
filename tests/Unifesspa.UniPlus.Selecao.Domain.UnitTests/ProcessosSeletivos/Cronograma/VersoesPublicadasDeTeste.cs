namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Montagem das versões publicadas, das fases e das etapas dos testes do início das fases, com instantes fixos.</summary>
internal static class VersoesPublicadasDeTeste
{
    internal static readonly DateTimeOffset Vigencia = new(2040, 1, 1, 0, 0, 0, TimeSpan.Zero);

    internal static readonly DateTimeOffset Abertura = new(2040, 3, 10, 0, 0, 0, TimeSpan.Zero);

    internal static readonly DadosDoInicioDasFases SemDados = new([], [], [], [], [], []);

    internal static FasesDaVersaoPublicada Versao(
        FaseDaVersaoPublicada fase, DateTimeOffset? vigenteAPartirDe = null, DateTimeOffset? substituidaEm = null) =>
        new(Guid.CreateVersion7(), vigenteAPartirDe ?? Vigencia, substituidaEm, [fase]);

    internal static FaseDaVersaoPublicada UmaFase(
        Guid? origem = null, DateTimeOffset? inicio = null, bool coletaInscricao = false, params EtapaDaVersaoPublicada[] etapas) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            TipoFaseOrigemId = origem ?? Guid.CreateVersion7(),
            Codigo = "FASE",
            TipoFaseNome = "Fase de teste publicada",
            Periodo = new JanelaDeTempo(inicio, null),
            ColetaInscricao = coletaInscricao,
            Etapas = etapas,
            Posicao = new PosicaoDaFaseNoCronograma(1, false),
        };

    /// <summary>A fase com período de início e fim, sem etapas; a identidade de origem pode ser repetida em outra versão.</summary>
    internal static FaseDaVersaoPublicada UmaFaseComPeriodo(
        DateTimeOffset? inicio, DateTimeOffset? fim, Guid? origem = null, Guid? unidadeResponsavelOrigemId = null) =>
        UmaFase(origem, inicio) with { Periodo = new JanelaDeTempo(inicio, fim), UnidadeResponsavelOrigemId = unidadeResponsavelOrigemId };

    /// <summary>O resultado definitivo do tipo de ato que a fase publica, pela identidade do item do edital.</summary>
    internal static IdentidadeDoItemDoEdital DefinitivoDaFase(FaseDaVersaoPublicada fase, string atoCodigo) =>
        IdentidadeDoItemDoEdital.DaFase(fase.TipoFaseOrigemId, atoCodigo, PapelDaPublicacaoPrevista.Definitivo);

    /// <summary>A fase que publica os resultados definitivos dos tipos de ato informados.</summary>
    internal static FaseDaVersaoPublicada ComDefinitivos(this FaseDaVersaoPublicada fase, params string[] atosCodigos) =>
        fase with { DefinitivosProprios = [.. atosCodigos.Select(codigo => DefinitivoDaFase(fase, codigo))] };

    /// <summary>A fase marcada para acontecer no mesmo momento da anterior.</summary>
    internal static FaseDaVersaoPublicada NoMesmoMomentoDaAnterior(this FaseDaVersaoPublicada fase) =>
        fase with { Posicao = fase.Posicao with { NoMesmoMomentoDaAnterior = true } };

    /// <summary>A publicação do resultado definitivo do tipo de ato da fase, no instante.</summary>
    internal static AtoPublicadoNoLugar PublicacaoDoDefinitivo(FaseDaVersaoPublicada fase, string atoCodigo, DateTimeOffset instante) =>
        new(fase.TipoFaseOrigemId, null, instante, DefinitivoDaFase(fase, atoCodigo));

    /// <summary>A versão com as fases na ordem do cronograma publicado; a ordem declarada de cada fase é a posição dela na lista.</summary>
    internal static FasesDaVersaoPublicada VersaoComFases(
        IReadOnlyList<FaseDaVersaoPublicada> fases, DateTimeOffset? vigenteAPartirDe = null, DateTimeOffset? substituidaEm = null) =>
        new(
            Guid.CreateVersion7(),
            vigenteAPartirDe ?? Vigencia,
            substituidaEm,
            [.. fases.Select(static (fase, posicao) => fase with { Posicao = new PosicaoDaFaseNoCronograma(posicao + 1, fase.Posicao.NoMesmoMomentoDaAnterior) })]);

    internal static EtapaDaVersaoPublicada UmaEtapa(DateTimeOffset? inicio = null) =>
        new(Guid.CreateVersion7(), "Etapa", new JanelaDeTempo(inicio, null));

    internal static InicioDasFases Inicio(FasesDaVersaoPublicada[] versoes, DadosDoInicioDasFases dados) => new(versoes, dados);

    internal static AtoPublicadoNoLugar AtoDaFase(Guid tipoFaseOrigemId, DateTimeOffset instante) =>
        new(tipoFaseOrigemId, null, instante);

    internal static AtoPublicadoNoLugar AtoDaEtapa(Guid etapaId, DateTimeOffset instante) =>
        new(null, etapaId, instante);
}
