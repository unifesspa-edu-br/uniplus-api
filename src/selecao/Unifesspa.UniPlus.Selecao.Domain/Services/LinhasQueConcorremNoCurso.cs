namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Entities;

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

    private LinhasQueConcorremNoCurso(ConfiguracaoPublicada configuracao, Guid etapaId, int ano)
    {
        _precisao = PrecisaoDaNotaDoEdital.DaOuMaisPrecisa(configuracao.Avaliacao.Classificacao);
        _regras = configuracao.Avaliacao.Classificacao?.RegrasEliminacao.ToList() ?? [];
        AreasDoDesempate = RegrasDoDesempate.AreasNaOrdemDoDesempate(RegrasDoDesempate.EmOrdem(configuracao.Avaliacao.CriteriosDesempate));
        _etapaId = etapaId;
        _ano = ano;
    }

    public IReadOnlyList<string> AreasDoDesempate { get; }

    public static LinhasQueConcorremNoCurso De(ConfiguracaoPublicada configuracao, Guid etapaId, int anoDaEdicao) =>
        new(configuracao ?? throw new ArgumentNullException(nameof(configuracao)), etapaId, anoDaEdicao);

    public IReadOnlyList<LinhaNoCurso> Apurar(ConflitoDoRetornoDoInep conflito, Guid cursoId)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        return [.. conflito.Linhas.SelectMany(linha => ValoresDaLinha(linha, cursoId).Select(valor =>
            new LinhaNoCurso(valor, Eliminada(linha, valor))))];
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
        List<LinhaNoCurso> concorrentes = [.. linhas.Where(static linha => !linha.Eliminada)];
        return concorrentes.Count > 0 && !conflito.Decisoes.Any(d => d.OfertaCursoId == cursoId &&
            concorrentes.Any(linha => linha.Valor.NumeroDaLinha == d.NumeroDaLinha));
    }

    public bool ConflitoPendente(ConflitoDoRetornoDoInep conflito)
    {
        ArgumentNullException.ThrowIfNull(conflito);
        return conflito.CursosAtuais.Any(cursoId => Pendente(conflito, cursoId));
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
                linha.Notas.ToDictionary(static n => n.AreaCodigo, static n => n.Nota, StringComparer.Ordinal)));
}

public sealed record LinhaNoCurso(LinhaComValorNoCurso Valor, bool Eliminada);
