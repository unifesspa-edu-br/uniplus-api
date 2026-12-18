namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

// O contexto guarda a memória da apuração para reaproveitar os inícios e reconhecer fases em cálculo.
internal sealed record ContextoDaApuracaoDoInicio(
    IReadOnlyList<FasesDaVersaoPublicada> Versoes,
    DadosDoInicioDasFases Dados,
    DateTimeOffset Agora,
    IReadOnlyList<DadoAAvaliar> DaPropriaFase,
    ILookup<Guid, DadoAAvaliar> TodosPorFase)
{
    private readonly Dictionary<Guid, DateTimeOffset?> _inicios = [];
    private readonly HashSet<Guid> _emApuracao = [];

    // Cada início é calculado uma vez; a fase que esperaria por si mesma não tem início durante o cálculo dela.
    internal DateTimeOffset? InicioDe(Guid tipoFaseOrigemId, Func<Guid, DateTimeOffset?> apurar)
    {
        if (_inicios.TryGetValue(tipoFaseOrigemId, out DateTimeOffset? conhecido))
        {
            return conhecido;
        }

        if (!_emApuracao.Add(tipoFaseOrigemId))
        {
            return null;
        }

        DateTimeOffset? inicio = apurar(tipoFaseOrigemId);
        _emApuracao.Remove(tipoFaseOrigemId);
        return _inicios[tipoFaseOrigemId] = inicio;
    }
}
