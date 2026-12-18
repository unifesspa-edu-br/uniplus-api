namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O dado que pode iniciar uma fase e como ele chegou: o período que a data alcançou, que espera a conclusão das fases
/// anteriores, ou o registro de algo que aconteceu (ato, importação, envio, inscrição, avaliação), que só inicia a fase se as
/// anteriores já estavam concluídas no instante dele.
/// </summary>
internal readonly record struct DadoAAvaliar(DadoQuePodeIniciarAFase Dado, bool ChegouPeloPeriodo);

/// <summary>
/// Quando cada fase começou, avaliando cada dado pela pergunta <see cref="CondicoesDoInicioDaFase"/> no cronograma da versão
/// publicada que se aplica a ele, e medindo a conclusão de cada fase anterior exigida por essa mesma versão. O início de uma
/// fase depende só do início das fases do momento anterior, nunca da lista completa das fases iniciadas; cada início é
/// apurado uma vez.
/// </summary>
internal sealed class ApuracaoDoInicioDasFases
{
    private readonly IReadOnlyList<FasesDaVersaoPublicada> _versoes;
    private readonly DadosDoInicioDasFases _dados;
    private readonly DateTimeOffset _agora;
    private readonly IReadOnlyList<DadoAAvaliar> _daPropriaFase;
    private readonly ILookup<Guid, DadoAAvaliar> _todosPorFase;
    private readonly Dictionary<Guid, DateTimeOffset?> _inicios = [];
    private readonly HashSet<Guid> _emApuracao = [];

    /// <param name="versoes">As versões já vigentes, da mais vigente para a mais antiga.</param>
    /// <param name="dados">Os dados que já tinham acontecido no instante da consulta.</param>
    /// <param name="agora">O instante da consulta.</param>
    /// <param name="daPropriaFase">Os dados que pertencem à própria fase.</param>
    /// <param name="deEtapaOuInscricao">Os dados que iniciam a fase sem serem dela.</param>
    internal ApuracaoDoInicioDasFases(
        IReadOnlyList<FasesDaVersaoPublicada> versoes,
        DadosDoInicioDasFases dados,
        DateTimeOffset agora,
        IReadOnlyList<DadoAAvaliar> daPropriaFase,
        IReadOnlyList<DadoAAvaliar> deEtapaOuInscricao)
    {
        _versoes = versoes;
        _dados = dados;
        _agora = agora;
        _daPropriaFase = daPropriaFase;
        _todosPorFase = daPropriaFase.Concat(deEtapaOuInscricao).ToLookup(static d => d.Dado.TipoFaseOrigemId);
    }

    /// <summary>
    /// O primeiro dado de cada fase que a pode iniciar: o de menor instante de início; no empate, o da própria fase antes dos
    /// demais, depois a ordem em que os dados foram listados.
    /// </summary>
    internal IReadOnlyList<DadoQuePodeIniciarAFase> PrimeirosDeTodos() =>
        [.. _todosPorFase.Select(PrimeiroQueInicia).OfType<InicioApurado>().Select(static i => i.Dado)];

    /// <summary>O primeiro dado de cada fase, entre os que pertencem à própria fase, que a pode iniciar.</summary>
    internal IReadOnlyList<DadoQuePodeIniciarAFase> PrimeirosDaPropriaFase() =>
        [.. _daPropriaFase.GroupBy(static d => d.Dado.TipoFaseOrigemId).Select(PrimeiroQueInicia).OfType<InicioApurado>().Select(static i => i.Dado)];

    private InicioApurado? PrimeiroQueInicia(IEnumerable<DadoAAvaliar> dadosDaFase) =>
        dadosDaFase
            .Select(dado => InicioPeloDado(dado) is { } inicio ? new InicioApurado(dado.Dado, inicio) : null)
            .OfType<InicioApurado>()
            .MinBy(static i => i.Instante);

    // Cada início é calculado uma vez. A fase que, pelos cronogramas de versões diferentes, esperaria por si mesma não tem
    // início apurado durante o cálculo dela.
    private DateTimeOffset? InicioDe(Guid tipoFaseOrigemId)
    {
        if (_inicios.TryGetValue(tipoFaseOrigemId, out DateTimeOffset? conhecido))
        {
            return conhecido;
        }

        return _emApuracao.Add(tipoFaseOrigemId) ? ApurarOInicioDe(tipoFaseOrigemId) : null;
    }

    private DateTimeOffset? ApurarOInicioDe(Guid tipoFaseOrigemId)
    {
        DateTimeOffset? inicio = PrimeiroQueInicia(_todosPorFase[tipoFaseOrigemId])?.Instante;
        _emApuracao.Remove(tipoFaseOrigemId);

        return _inicios[tipoFaseOrigemId] = inicio;
    }

    private DateTimeOffset? InicioPeloDado(DadoAAvaliar avaliar)
    {
        DadoQuePodeIniciarAFase dado = avaliar.Dado;
        FasesDaVersaoPublicada? versao = VersaoDoCronogramaDoDado(dado);
        IReadOnlyList<Guid> exigidas = versao?.FasesAnterioresExigidas(dado.TipoFaseOrigemId) ?? [];
        Dictionary<Guid, DateTimeOffset> conclusoes = ConclusoesDas(exigidas, versao);
        DateTimeOffset instanteDaAvaliacao = avaliar.ChegouPeloPeriodo ? _agora : dado.Instante;
        Result<DateTimeOffset> resposta = CondicoesDoInicioDaFase.PodeComecar(dado, exigidas, conclusoes, instanteDaAvaliacao);

        return resposta.IsSuccess && ComecaDentroDoQueAVersaoDeclara(resposta.Value, avaliar, versao, conclusoes) ? resposta.Value : null;
    }

    // A data que espera a conclusão da anterior só inicia a fase pelo cronograma da versão que a declarou se a versão ainda
    // vigia quando a espera acabou e se a espera acabou dentro do período que a versão declara para a fase: a anterior que
    // conclui depois do fim do período deixa a fase impedida, e só a retificação que prorroga o período a libera.
    private static bool ComecaDentroDoQueAVersaoDeclara(
        DateTimeOffset inicio, DadoAAvaliar avaliar, FasesDaVersaoPublicada? versao, IReadOnlyDictionary<Guid, DateTimeOffset> conclusoes) =>
        (inicio == avaliar.Dado.Instante || ComecaEnquantoAVersaoVige(inicio, versao))
        && (!avaliar.ChegouPeloPeriodo || !EsperouPelaAnterior(avaliar.Dado, versao, conclusoes)
            || ComecaNoPeriodoDaFase(inicio, avaliar.Dado.TipoFaseOrigemId, versao));

    private static bool EsperouPelaAnterior(
        DadoQuePodeIniciarAFase dado, FasesDaVersaoPublicada? versao, IReadOnlyDictionary<Guid, DateTimeOffset> conclusoes)
    {
        DateTimeOffset data = versao?.Fases.FirstOrDefault(f => f.TipoFaseOrigemId == dado.TipoFaseOrigemId)?.Periodo.Inicio ?? dado.Instante;
        DateTimeOffset abertura = data < dado.Instante ? data : dado.Instante;
        return conclusoes.Values.Any(conclusao => conclusao > abertura);
    }

    private static bool ComecaEnquantoAVersaoVige(DateTimeOffset inicio, FasesDaVersaoPublicada? versao) =>
        versao?.SubstituidaEm is not { } substituidaEm || inicio < substituidaEm;

    private static bool ComecaNoPeriodoDaFase(DateTimeOffset inicio, Guid tipoFaseOrigemId, FasesDaVersaoPublicada? versao) =>
        versao?.Fases.FirstOrDefault(f => f.TipoFaseOrigemId == tipoFaseOrigemId)?.Periodo.PosicaoDe(inicio) is not PosicaoNaJanela.Depois;

    // A versão que o dado amarra; o dado que vale pela identidade da fase usa a versão vigente que a traz no instante dele.
    private FasesDaVersaoPublicada? VersaoDoCronogramaDoDado(DadoQuePodeIniciarAFase dado) =>
        dado.VersaoAplicavel
        ?? _versoes.FirstOrDefault(v => v.Vigorou && v.VigenteAPartirDe <= dado.Instante && v.TemAFase(dado.TipoFaseOrigemId))
        ?? _versoes.FirstOrDefault(v => v.TemAFase(dado.TipoFaseOrigemId));

    private Dictionary<Guid, DateTimeOffset> ConclusoesDas(IReadOnlyList<Guid> exigidas, FasesDaVersaoPublicada? versao) =>
        versao is null
            ? []
            : exigidas
                .Select(exigida => (Fase: exigida, Conclusao: ConclusaoDe(exigida, versao)))
                .Where(static par => par.Conclusao is not null)
                .ToDictionary(static par => par.Fase, static par => par.Conclusao!.Value);

    // A fase anterior concluiu como a versão do cronograma a declara: o período e os definitivos que ela tem nessa versão.
    private DateTimeOffset? ConclusaoDe(Guid anterior, FasesDaVersaoPublicada versao)
    {
        FaseDaVersaoPublicada fase = versao.Fases.First(f => f.TipoFaseOrigemId == anterior);

        return ConclusaoDaFase.Instante(InicioDe(anterior), fase.Periodo, [.. fase.DefinitivosProprios.Select(_dados.PrimeiraPublicacaoDe)]);
    }

    private sealed record InicioApurado(DadoQuePodeIniciarAFase Dado, DateTimeOffset Instante);
}
