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
internal static class ApuracaoDoInicioDasFases
{
    /// <summary>
    /// O primeiro dado de cada fase que a pode iniciar: o de menor instante de início; no empate, o da própria fase antes dos
    /// demais, depois a ordem em que os dados foram listados.
    /// </summary>
    internal static IReadOnlyList<DadoQuePodeIniciarAFase> PrimeirosDeTodos(ContextoDaApuracaoDoInicio contexto) =>
        [.. contexto.TodosPorFase.Select(dados => PrimeiroQueInicia(contexto, dados)).OfType<InicioApurado>().Select(static i => i.Dado)];

    /// <summary>O primeiro dado de cada fase, entre os que pertencem à própria fase, que a pode iniciar.</summary>
    internal static IReadOnlyList<DadoQuePodeIniciarAFase> PrimeirosDaPropriaFase(ContextoDaApuracaoDoInicio contexto) =>
        [.. contexto.DaPropriaFase.GroupBy(static d => d.Dado.TipoFaseOrigemId).Select(dados => PrimeiroQueInicia(contexto, dados)).OfType<InicioApurado>().Select(static i => i.Dado)];

    private static InicioApurado? PrimeiroQueInicia(ContextoDaApuracaoDoInicio contexto, IEnumerable<DadoAAvaliar> dadosDaFase) =>
        dadosDaFase
            .Select(dado => InicioPeloDado(contexto, dado) is { } inicio ? new InicioApurado(dado.Dado, inicio) : null)
            .OfType<InicioApurado>()
            .MinBy(static i => i.Instante);

    // Cada início é calculado uma vez. A fase que, pelos cronogramas de versões diferentes, esperaria por si mesma não tem
    // início apurado durante o cálculo dela.
    private static DateTimeOffset? InicioDe(ContextoDaApuracaoDoInicio contexto, Guid tipoFaseOrigemId)
    {
        if (contexto.Inicios.TryGetValue(tipoFaseOrigemId, out DateTimeOffset? conhecido))
        {
            return conhecido;
        }

        return contexto.EmApuracao.Add(tipoFaseOrigemId) ? ApurarOInicioDe(contexto, tipoFaseOrigemId) : null;
    }

    private static DateTimeOffset? ApurarOInicioDe(ContextoDaApuracaoDoInicio contexto, Guid tipoFaseOrigemId)
    {
        DateTimeOffset? inicio = PrimeiroQueInicia(contexto, contexto.TodosPorFase[tipoFaseOrigemId])?.Instante;
        contexto.EmApuracao.Remove(tipoFaseOrigemId);

        return contexto.Inicios[tipoFaseOrigemId] = inicio;
    }

    private static DateTimeOffset? InicioPeloDado(ContextoDaApuracaoDoInicio contexto, DadoAAvaliar avaliar)
    {
        DadoQuePodeIniciarAFase dado = avaliar.Dado;
        FasesDaVersaoPublicada? versao = VersaoDoCronogramaDoDado(contexto, dado);
        IReadOnlyList<Guid> exigidas = versao?.FasesAnterioresExigidas(dado.TipoFaseOrigemId) ?? [];
        Dictionary<Guid, DateTimeOffset> conclusoes = ConclusoesDas(contexto, exigidas, versao);
        DateTimeOffset instanteDaAvaliacao = avaliar.ChegouPeloPeriodo ? contexto.Agora : dado.Instante;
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
    private static FasesDaVersaoPublicada? VersaoDoCronogramaDoDado(ContextoDaApuracaoDoInicio contexto, DadoQuePodeIniciarAFase dado) =>
        dado.VersaoAplicavel
        ?? contexto.Versoes.FirstOrDefault(v => v.Vigorou && v.VigenteAPartirDe <= dado.Instante && v.TemAFase(dado.TipoFaseOrigemId))
        ?? contexto.Versoes.FirstOrDefault(v => v.TemAFase(dado.TipoFaseOrigemId));

    private static Dictionary<Guid, DateTimeOffset> ConclusoesDas(ContextoDaApuracaoDoInicio contexto, IReadOnlyList<Guid> exigidas, FasesDaVersaoPublicada? versao) =>
        versao is null
            ? []
            : exigidas
                .Select(exigida => (Fase: exigida, Conclusao: ConclusaoDe(contexto, exigida, versao)))
                .Where(static par => par.Conclusao is not null)
                .ToDictionary(static par => par.Fase, static par => par.Conclusao!.Value);

    // A fase anterior concluiu como a versão do cronograma a declara: o período e os definitivos que ela tem nessa versão.
    private static DateTimeOffset? ConclusaoDe(ContextoDaApuracaoDoInicio contexto, Guid anterior, FasesDaVersaoPublicada versao)
    {
        FaseDaVersaoPublicada fase = versao.Fases.First(f => f.TipoFaseOrigemId == anterior);

        return ConclusaoDaFase.Instante(InicioDe(contexto, anterior), fase.Periodo, [.. fase.DefinitivosProprios.Select(contexto.Dados.PrimeiraPublicacaoDe)]);
    }

    private sealed record InicioApurado(DadoQuePodeIniciarAFase Dado, DateTimeOffset Instante);
}

// O contexto guarda a memória da apuração para reaproveitar os inícios e reconhecer fases em cálculo.
internal sealed record ContextoDaApuracaoDoInicio(
    IReadOnlyList<FasesDaVersaoPublicada> Versoes,
    DadosDoInicioDasFases Dados,
    DateTimeOffset Agora,
    IReadOnlyList<DadoAAvaliar> DaPropriaFase,
    ILookup<Guid, DadoAAvaliar> TodosPorFase,
    Dictionary<Guid, DateTimeOffset?> Inicios,
    HashSet<Guid> EmApuracao);
