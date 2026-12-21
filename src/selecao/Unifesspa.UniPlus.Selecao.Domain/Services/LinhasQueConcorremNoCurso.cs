namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Entities;

using Enums;

using Interfaces;

using ProcessosSeletivos.Desempate;
using ProcessosSeletivos.Eliminacao;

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
        int? decidida = NumeroDaLinhaDecididaNoCurso(conflito, cursoId, linhas);
        if (DecisaoConcorre(conflito, cursoId, linhas)) return new(decidida, DestinoDaLinhaNoCurso.Vale);
        if (Pendente(conflito, cursoId, linhas)) return new(null, DestinoDaLinhaNoCurso.AguardaDecisao);
        return new(decidida ?? EscolherQuandoNenhumaConcorre(conflito, linhas), DestinoDaLinhaNoCurso.Vale);
    }

    private int EscolherQuandoNenhumaConcorre(ConflitoDoRetornoDoInep conflito, IReadOnlyList<LinhaNoCurso> linhas)
    {
        IndicacaoNoCurso indicacao = IndicacaoDaLinhaPorCurso.Indicar([.. linhas.Select(l => l.Valor)], AreasDoDesempate);
        if (indicacao.NumeroDaLinhaIndicada is int numero) return numero;
        return LinhaRepresentanteDaPessoa.Escolher([.. conflito.Linhas.Where(l =>
            indicacao.NumerosDasLinhasEmpatadas.Contains(l.NumeroDaLinha))]).NumeroDaLinha;
    }

    private static int? NumeroDaLinhaDecididaNoCurso(ConflitoDoRetornoDoInep conflito, Guid cursoId, IReadOnlyList<LinhaNoCurso> linhas) =>
        conflito.Decisoes.Where(d => d.OfertaCursoId == cursoId && linhas.Any(l => l.Valor.NumeroDaLinha == d.NumeroDaLinha))
            .Select(d => (int?)d.NumeroDaLinha).FirstOrDefault();

    public bool Pendente(ConflitoDoRetornoDoInep conflito, Guid cursoId)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        return Pendente(conflito, cursoId, Apurar(conflito, cursoId));
    }

    public static bool Pendente(ConflitoDoRetornoDoInep conflito, Guid cursoId, IReadOnlyList<LinhaNoCurso> linhas)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        ArgumentNullException.ThrowIfNull(linhas);
        return linhas.Any(static linha => !linha.Eliminada) && !ExisteDecisaoSobreLinhaConcorrente(conflito, cursoId, linhas);
    }

    public bool DecisaoConcorre(ConflitoDoRetornoDoInep conflito, Guid cursoId)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        return DecisaoConcorre(conflito, cursoId, Apurar(conflito, cursoId));
    }

    public static bool DecisaoConcorre(ConflitoDoRetornoDoInep conflito, Guid cursoId, IReadOnlyList<LinhaNoCurso> linhas)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        ArgumentNullException.ThrowIfNull(linhas);
        return ExisteDecisaoSobreLinhaConcorrente(conflito, cursoId, linhas);
    }

    private static bool ExisteDecisaoSobreLinhaConcorrente(ConflitoDoRetornoDoInep conflito, Guid cursoId, IReadOnlyList<LinhaNoCurso> linhas) =>
        conflito.Decisoes.Any(decisao => decisao.OfertaCursoId == cursoId &&
            linhas.Any(linha => !linha.Eliminada && linha.Valor.NumeroDaLinha == decisao.NumeroDaLinha));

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
