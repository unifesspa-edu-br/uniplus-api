namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Entities;

using Enums;

using Interfaces;

using ProcessosSeletivos.Desempate;
using ProcessosSeletivos.Eliminacao;

using Unifesspa.UniPlus.Regras.Services;

using ValueObjects;

public sealed class LinhasQueConcorremNoCurso
{
    private readonly PrecisaoDaNotaDoEdital _precisao;
    private readonly IReadOnlyList<RegraEliminacao> _regras;
    private readonly Guid _etapaId;
    private readonly int _ano;
    private readonly ConfiguracaoPublicada _configuracao;
    private EditalParaApuracaoDaNota? _edital;

    private LinhasQueConcorremNoCurso(ConfiguracaoPublicada configuracao, Guid etapaId, int ano)
    {
        _configuracao = configuracao;
        _precisao = PrecisaoDaNotaDoEdital.DaOuMaisPrecisa(configuracao.Avaliacao.Classificacao);
        _regras = configuracao.Avaliacao.Classificacao?.RegrasEliminacao.ToList() ?? [];
        AreasDoDesempate = RegrasDoDesempate.AreasNaOrdemDoDesempate(RegrasDoDesempate.EmOrdem(configuracao.Avaliacao.CriteriosDesempate));
        _etapaId = etapaId;
        _ano = ano;
    }

    public IReadOnlyList<string> AreasDoDesempate { get; }

    public static LinhasQueConcorremNoCurso De(ConfiguracaoPublicada configuracao, Guid etapaId, int anoDaEdicao) =>
        new(configuracao ?? throw new ArgumentNullException(nameof(configuracao)), etapaId, anoDaEdicao);

    public ConflitoDoRetornoDoInep Completar(ConflitoDoRetornoDoInep conflito)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        if (!conflito.Linhas.Any(l => conflito.CursosAtuais.Any(c => !l.Avaliacoes.Any(a => a.OfertaCursoId == c)))) return conflito;
        EditalParaApuracaoDaNota edital = _edital ??= EditalParaApuracaoDaNota.De(_configuracao);
        return conflito with { Linhas = [.. conflito.Linhas.Select(l => CompletarLinha(l, conflito.CursosAtuais, edital))] };
    }

    private static LinhaDoConflito CompletarLinha(LinhaDoConflito linha, IReadOnlyList<Guid> cursos, EditalParaApuracaoDaNota edital) =>
        linha with
        {
            Avaliacoes = [.. linha.Avaliacoes, .. cursos.Where(c => !linha.Avaliacoes.Any(a => a.OfertaCursoId == c))
            .Select(c => Calcular(linha, c, edital))]
        };

    private static AvaliacaoDaLinhaDoConflito Calcular(LinhaDoConflito linha, Guid curso, EditalParaApuracaoDaNota edital)
    {
        string grupo = ApuracaoDaNotaDoEnem.GrupoDa(edital.GrupoPorOferta, curso);
        MediaPonderada media = ApuracaoDaNotaDoEnem.Apurar(
            [.. linha.Notas.Select(static n => new ResultadoDaAreaNoRetorno(n.AreaCodigo, n.Nota, n.Situacao))],
            ApuracaoDaNotaDoEnem.PesosDo(edital.Quadro, grupo));
        return new(curso, grupo, media.SomaPonderada, media.SomaDosPesos, true);
    }

    public IReadOnlyList<LinhaNoCurso> Apurar(ConflitoDoRetornoDoInep conflito, Guid cursoId)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        return [.. conflito.Linhas.SelectMany(linha => ValoresDaLinha(linha, cursoId).Select(valor =>
            new LinhaNoCurso(valor, Eliminada(linha, valor))))];
    }

    public LinhaQueValeNoCurso LinhaQueVale(ConflitoDoRetornoDoInep conflito, Guid cursoId)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        IReadOnlyList<LinhaNoCurso> linhas = Apurar(conflito, cursoId);
        if (linhas.Count == 0) return new(null, DestinoDaLinhaNoCurso.SemLinha);
        if (linhas.All(static linha => linha.Eliminada)) return new(LinhaDasNotasRegistradas(conflito, cursoId, linhas), DestinoDaLinhaNoCurso.NenhumaConcorre);
        return LinhaConcorrenteDecidida(conflito, cursoId, linhas) is int decidida
            ? new(decidida, DestinoDaLinhaNoCurso.Vale)
            : new(null, DestinoDaLinhaNoCurso.AguardaDecisao);
    }

    public bool Pendente(ConflitoDoRetornoDoInep conflito, Guid cursoId)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        return Pendente(conflito, cursoId, Apurar(conflito, cursoId));
    }

    public static bool Pendente(ConflitoDoRetornoDoInep conflito, Guid cursoId, IReadOnlyList<LinhaNoCurso> linhas)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        ArgumentNullException.ThrowIfNull(linhas);
        return linhas.Any(static linha => !linha.Eliminada) && LinhaConcorrenteDecidida(conflito, cursoId, linhas) is null;
    }

    // A linha que a banca escolheu antes de a regra a eliminar; sem escolha, a que a indicação aponta entre todas (ADR-0149).
    private int LinhaDasNotasRegistradas(ConflitoDoRetornoDoInep conflito, Guid cursoId, IReadOnlyList<LinhaNoCurso> eliminadas) =>
        LinhaDecidida(conflito, cursoId, eliminadas) ?? LinhaIndicadaEntreEliminadas(conflito, eliminadas);

    // Nenhuma dessas linhas concorre, e por isso o empate não vai à banca: comparam-se também as áreas que o edital não usa no desempate.
    private int LinhaIndicadaEntreEliminadas(ConflitoDoRetornoDoInep conflito, IReadOnlyList<LinhaNoCurso> eliminadas)
    {
        IndicacaoNoCurso indicacao = IndicacaoDaLinhaPorCurso.Indicar(
            [.. eliminadas.Select(static linha => linha.Valor)], [.. AreasDoDesempate.Union(AreaDoEnem.Todas, StringComparer.Ordinal)]);
        return DesempatePelaPresenca.Escolher([.. conflito.Linhas.Where(linha => indicacao.LinhasRestantes.Contains(linha.NumeroDaLinha))]).NumeroDaLinha;
    }

    private static int? LinhaConcorrenteDecidida(ConflitoDoRetornoDoInep conflito, Guid cursoId, IReadOnlyList<LinhaNoCurso> linhas) =>
        LinhaDecidida(conflito, cursoId, [.. linhas.Where(static linha => !linha.Eliminada)]);

    private static int? LinhaDecidida(ConflitoDoRetornoDoInep conflito, Guid cursoId, IReadOnlyList<LinhaNoCurso> linhas) =>
        conflito.Decisoes.Where(decisao => decisao.OfertaCursoId == cursoId && linhas.Any(linha => linha.Valor.NumeroDaLinha == decisao.NumeroDaLinha))
            .Select(static decisao => (int?)decisao.NumeroDaLinha).FirstOrDefault();

    public bool ConflitoPendente(ConflitoDoRetornoDoInep conflito)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        return conflito.Linhas.Count == 0 || conflito.CursosAtuais.Any(cursoId => Pendente(conflito, cursoId));
    }

    private bool Eliminada(LinhaDoConflito linha, LinhaComValorNoCurso valor)
    {
        AreaDaAvaliacao[] areas = [.. linha.Notas.Select(static nota => new AreaDaAvaliacao(nota.AreaCodigo, nota.Nota, nota.Situacao))];
        AvaliacaoParaEliminacao avaliacao = new(areas, EvidenciaDoRetornoDoInep.ComResultado(_ano),
            [new ResultadoNaEtapa(_etapaId, valor.ValorNaPrecisao, false)]);
        return ApuracaoDasEliminacoes.Apurar(_regras, avaliacao).Count != 0;
    }

    private IEnumerable<LinhaComValorNoCurso> ValoresDaLinha(LinhaDoConflito linha, Guid cursoId) =>
        linha.Avaliacoes.Where(a => a.OfertaCursoId == cursoId).Select(a =>
            new LinhaComValorNoCurso(linha.NumeroDaLinha, _precisao.Cortar(new MediaPonderada(a.SomaPonderada, a.SomaDosPesos)),
                linha.Notas.ToDictionary(static n => n.AreaCodigo, static n => n.Nota, StringComparer.Ordinal),
                linha.Notas.Any(static n => n.Situacao != SituacaoDaProvaNoEnem.Ausente)));
}

public sealed record LinhaNoCurso(LinhaComValorNoCurso Valor, bool Eliminada);
