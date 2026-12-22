namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Entities;

using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>Uma etapa que já começou, pela identidade dela, e se a versão publicada vigente ainda a traz.</summary>
public sealed record EtapaIniciada(Guid Id, string Nome, bool NaVersaoVigente);

/// <summary>
/// As fases do cronograma publicado que já começaram, com a unidade que cada uma tem na versão publicada, pela
/// identidade estável da fase (o tipo de fase de origem), e as que ainda estão no cronograma da versão publicada
/// vigente, e as etapas que já começaram. É o dado de que a retificação precisa para recusar a troca da unidade e a
/// remoção de uma fase ou de uma etapa em andamento.
/// </summary>
public sealed record FasesIniciadas
{
    private readonly Dictionary<Guid, Guid?> _unidadesPublicadas;
    private readonly Dictionary<Guid, CitacaoDaFase> _citacoesNaVersaoVigente;
    private readonly Dictionary<Guid, EtapaIniciada> _etapas;
    private readonly HashSet<Guid> _fasesProdutoras;
    private readonly HashSet<string> _chavesComChamada;

    /// <summary>
    /// Cria o conjunto a partir do tipo de fase de origem e da unidade publicada de cada fase iniciada, e da citação (o nome) das
    /// fases iniciadas que a versão publicada vigente ainda traz no cronograma: só essas podem ser removidas. As etapas
    /// iniciadas seguem a mesma regra. As fases produtoras são as que começaram por algo que pertence à própria fase: a
    /// janela dela, um ato dela ou uma decisão no lugar dela.
    /// </summary>
    public FasesIniciadas(
        IEnumerable<KeyValuePair<Guid, Guid?>> unidadesPublicadas,
        IEnumerable<KeyValuePair<Guid, CitacaoDaFase>>? citacoesNaVersaoVigente = null,
        IEnumerable<EtapaIniciada>? etapas = null,
        IEnumerable<Guid>? fasesProdutoras = null,
        IEnumerable<string>? chavesComChamada = null)
    {
        ArgumentNullException.ThrowIfNull(unidadesPublicadas);

        _unidadesPublicadas = new(unidadesPublicadas);
        _citacoesNaVersaoVigente = new(citacoesNaVersaoVigente ?? []);
        _etapas = (etapas ?? []).ToDictionary(static e => e.Id);
        _fasesProdutoras = [.. fasesProdutoras ?? []];
        _chavesComChamada = new HashSet<string>(chavesComChamada ?? [], StringComparer.Ordinal);
    }

    /// <summary>Nenhuma fase iniciada: o rascunho, que nunca foi publicado.</summary>
    public static FasesIniciadas Nenhuma { get; } = new([]);

    /// <summary>Se a etapa já começou: a janela dela abriu, ela tem ato ou registro próprio, ou já terminou. A abertura de uma etapa não inicia as outras da fase.</summary>
    public bool ContemEtapa(Guid etapaId) => _etapas.ContainsKey(etapaId);

    /// <summary>
    /// Se a avaliação no lugar já começou: a fase, só quando ela mesma produziu um início; a etapa, como em
    /// <see cref="ContemEtapa"/>. A janela de uma etapa e a inscrição recebida não iniciam a avaliação da fase.
    /// </summary>
    public bool AvaliacaoComecou(LugarDaDecisao lugar)
    {
        ArgumentNullException.ThrowIfNull(lugar);

        return lugar.TipoFaseOrigemId is { } fase
            ? _fasesProdutoras.Contains(fase)
            : lugar.EtapaProcessoId is { } etapa && ContemEtapa(etapa);
    }

    /// <summary>Se a fase de origem informada já começou.</summary>
    public bool Contem(Guid tipoFaseOrigemId) => _unidadesPublicadas.ContainsKey(tipoFaseOrigemId);

    /// <summary>Se a fase tem chamada publicada, tenha ou não começado: a chamada guarda a chave dela.</summary>
    public bool TemChamada(FaseCronograma fase)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return _chavesComChamada.Contains(fase.Chave.Valor);
    }

    /// <summary>Se a fase já começou e a unidade dela não é a publicada.</summary>
    public bool UnidadeTrocada(FaseCronograma fase)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return _unidadesPublicadas.TryGetValue(fase.TipoFaseOrigemId, out Guid? publicada)
            && publicada != fase.UnidadeResponsavel?.OrigemId;
    }

    /// <summary>
    /// A citação, pelo nome na versão publicada vigente, das fases iniciadas que ela ainda traz e que não estão entre as
    /// informadas. A fase que já saiu de uma versão anterior não conta como removida agora.
    /// </summary>
    public IEnumerable<CitacaoDaFase> CitacoesDasFasesRemovidas(IEnumerable<FaseCronograma> fases)
    {
        ArgumentNullException.ThrowIfNull(fases);

        HashSet<Guid> restantes = [.. fases.Select(static f => f.TipoFaseOrigemId)];

        return _citacoesNaVersaoVigente.Where(f => !restantes.Contains(f.Key)).Select(static f => f.Value);
    }

    /// <summary>
    /// A citação da fase pelo nome que ela tem na versão publicada vigente; sem ela na versão vigente, a da própria
    /// fase. O código segue sendo a identidade da fase; só o texto da recusa usa o nome.
    /// </summary>
    public CitacaoDaFase CitacaoPublicada(FaseCronograma fase)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return _citacoesNaVersaoVigente.TryGetValue(fase.TipoFaseOrigemId, out CitacaoDaFase? publicada) ? publicada : fase.Citacao;
    }

    /// <summary>As etapas iniciadas que a versão publicada vigente ainda traz e que não estão entre as informadas.</summary>
    public IEnumerable<EtapaIniciada> EtapasRemovidas(IEnumerable<EtapaProcesso> etapas)
    {
        ArgumentNullException.ThrowIfNull(etapas);

        HashSet<Guid> restantes = [.. etapas.Select(static e => e.Id)];

        return _etapas.Values.Where(e => e.NaVersaoVigente && !restantes.Contains(e.Id));
    }
}
