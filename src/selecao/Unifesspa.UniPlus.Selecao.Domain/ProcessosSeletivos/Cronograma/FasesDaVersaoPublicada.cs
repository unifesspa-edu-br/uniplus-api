namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As fases que uma versão publicada do processo declara e o período em que a versão vigorou: vigente a partir de um
/// instante e, quando outra a sucedeu, substituída em outro. É só o que o início das fases precisa do cronograma.
/// </summary>
public sealed record FasesDaVersaoPublicada(
    Guid VersaoId,
    DateTimeOffset VigenteAPartirDe,
    DateTimeOffset? SubstituidaEm,
    IReadOnlyList<FaseDaVersaoPublicada> Fases)
{
    /// <summary>
    /// Se a versão chegou a vigorar. A versão sucedida no mesmo instante em que passou a vigir nunca vigorou, e o período
    /// que ela declarava não é evidência de nada.
    /// </summary>
    public bool Vigorou => SubstituidaEm != VigenteAPartirDe;

    /// <summary>As fases que contêm a etapa nesta versão; a etapa se liga à fase pelo código dela, e mais de uma fase pode contê-la.</summary>
    public IEnumerable<FaseDaVersaoPublicada> FasesComAEtapa(Guid etapaId) =>
        Fases.Where(f => f.Etapas.Any(e => e.Id == etapaId));

    /// <summary>Se alguma fase desta versão tem o tipo de fase de origem informado.</summary>
    public bool TemAFase(Guid tipoFaseOrigemId) =>
        Fases.Any(f => f.TipoFaseOrigemId == tipoFaseOrigemId);

    /// <summary>Se alguma fase desta versão tem a etapa informada.</summary>
    public bool TemAEtapa(Guid etapaId) =>
        Fases.Any(f => f.Etapas.Any(e => e.Id == etapaId));

    /// <summary>
    /// A fase que recebe a inscrição no instante: a que coleta inscrição com o período aberto nele e, sem período que o
    /// contenha, a primeira que coleta, a mesma que determina o período de inscrição do edital. Nula quando nenhuma coleta.
    /// </summary>
    public FaseDaVersaoPublicada? FaseQueRecebeInscricaoEm(DateTimeOffset instante)
    {
        List<FaseDaVersaoPublicada> quemColeta = [.. Fases.Where(static f => f.ColetaInscricao)];

        return quemColeta.FirstOrDefault(f => f.Periodo.Inicio <= instante && (f.Periodo.Fim is null || instante <= f.Periodo.Fim)) ?? quemColeta.FirstOrDefault();
    }

    /// <summary>
    /// As fases de que a fase precisa esperar a conclusão: as do momento imediatamente anterior ao dela na ordem do cronograma
    /// desta versão, menos as que têm o período coincidindo em parte com o da fase, que dispensam a espera. As fases marcadas
    /// para acontecer no mesmo momento da anterior estão no mesmo momento e não esperam umas pelas outras. Vazia quando a fase
    /// não tem anterior ou não está nesta versão.
    /// </summary>
    public IReadOnlyList<Guid> FasesAnterioresExigidas(Guid tipoFaseOrigemId) =>
        Fases.FirstOrDefault(f => f.TipoFaseOrigemId == tipoFaseOrigemId) is { } fase ? AnterioresDaFase(fase) : [];

    private IReadOnlyList<Guid> AnterioresDaFase(FaseDaVersaoPublicada fase)
    {
        IReadOnlyDictionary<int, int> momentos = OrdemDoCronograma.MomentosPorOrdem(Fases.Select(static f => (f.Posicao.Ordem, f.Posicao.NoMesmoMomentoDaAnterior)));

        return
        [
            .. Fases
                .Where(f => momentos[f.Posicao.Ordem] == momentos[fase.Posicao.Ordem] - 1 && !f.Periodo.CoincideEmParteComAPosterior(fase.Periodo))
                .Select(static f => f.TipoFaseOrigemId),
        ];
    }

    /// <summary>
    /// A primeira das datas informadas que já chegou a <paramref name="agora"/> enquanto a versão vigia. A data que coincide
    /// com o instante da substituição não conta, e data ausente nunca conta. Nula quando nenhuma conta.
    /// </summary>
    public DateTimeOffset? PrimeiraDataQueChegouEnquantoVigia(IEnumerable<DateTimeOffset?> datas, DateTimeOffset agora) =>
        datas.Where(d => d <= agora && (SubstituidaEm is null || d < SubstituidaEm)).Min();
}

/// <summary>
/// Uma fase da versão publicada, com o período, as etapas, o lugar no cronograma e os resultados definitivos que a versão
/// declara para ela. Os definitivos próprios são os itens que a fase mesma publica com o papel de resultado definitivo.
/// </summary>
public sealed record FaseDaVersaoPublicada
{
    public required Guid Id { get; init; }

    public required Guid TipoFaseOrigemId { get; init; }

    public required string Codigo { get; init; }

    /// <summary>A chave da fase no edital; quem publica uma chamada guarda esta chave.</summary>
    public string? Chave { get; init; }

    public required string TipoFaseNome { get; init; }

    public Guid? UnidadeResponsavelOrigemId { get; init; }

    public required JanelaDeTempo Periodo { get; init; }

    public bool ColetaInscricao { get; init; }

    public IReadOnlyList<EtapaDaVersaoPublicada> Etapas { get; init; } = [];

    public required PosicaoDaFaseNoCronograma Posicao { get; init; }

    public IReadOnlyList<IdentidadeDoItemDoEdital> DefinitivosProprios { get; init; } = [];

    /// <summary>A fase citada pelo nome que a versão publicada guardou.</summary>
    public CitacaoDaFase Citacao => new(TipoFaseNome);

    /// <summary>
    /// Se o item do edital, pela chave que o ato publicado guarda, é desta fase ou de uma etapa dela. A chave cita a fase de
    /// origem ou a etapa, que valem de uma versão para outra.
    /// </summary>
    public bool ContemOLugarDe(string itemDoEdital) =>
        IdentidadeDoItemDoEdital.LugarGravadoNaChave(itemDoEdital) is { } lugar
        && (lugar.TipoFaseOrigemId == TipoFaseOrigemId || Etapas.Any(e => e.Id == lugar.EtapaProcessoId));
}

/// <summary>
/// Onde a fase está no cronograma que a versão declara: a ordem declarada e a marca de que ela acontece no mesmo momento da
/// fase anterior.
/// </summary>
public sealed record PosicaoDaFaseNoCronograma(int Ordem, bool NoMesmoMomentoDaAnterior);

/// <summary>Uma etapa da fase, com o período próprio que a versão declara.</summary>
public sealed record EtapaDaVersaoPublicada(Guid Id, string Nome, JanelaDeTempo Periodo);
