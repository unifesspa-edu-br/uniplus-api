namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma edição do ENEM comparada para dar a nota de uma participação, num cálculo registrado.</summary>
public sealed class EdicaoComparadaNaNota
{
    private readonly List<EliminacaoNaEdicaoComparada> _eliminacoes = [];

    public Guid CalculoId { get; private init; }
    public Guid InscricaoId { get; private init; }
    public Guid OfertaCursoOrigemId { get; private init; }

    /// <summary>Guardado por valor, sem chave estrangeira: a etapa pertence à configuração do processo.</summary>
    public Guid EtapaId { get; private init; }

    public string EdicaoCodigo { get; private init; } = null!;
    public SituacaoDaEdicaoComparada Situacao { get; private init; }

    /// <summary>Existe também na edição eliminada, que não concorre; nulo só na edição sem resultado.</summary>
    public decimal? ValorComparado { get; private init; }

    /// <summary>
    /// O valor comparado antes do acréscimo do Fator, igual a ele para quem não tem o acréscimo; nulo só na edição sem resultado.
    /// </summary>
    public decimal? ValorSemAcrescimo { get; private init; }

    /// <summary>As notas que deram o valor comparado, inclusive a de quem foi eliminado; nulas só na edição sem resultado.</summary>
    public NotasDasAreasDoEnem? NotasDasAreas { get; private init; }

    /// <summary>Se o zero da Redação vem da ausência nessa prova, e não de uma nota obtida.</summary>
    public bool FaltouARedacao { get; private init; }

    public bool Usada { get; private init; }

    /// <summary>Por que esta foi a edição usada; nulo nas demais.</summary>
    public MotivoDaEscolhaDaEdicao? MotivoDaEscolha { get; private init; }

    /// <summary>A área do ENEM que decidiu a escolha; nula quando o motivo não é o desempate por área.</summary>
    public string? AreaDoDesempate { get; private init; }

    /// <summary>Todas as regras do edital que atingem a edição. A causa é da edição: quem tem outra válida não é eliminado.</summary>
    public IReadOnlyCollection<EliminacaoNaEdicaoComparada> Eliminacoes => _eliminacoes.AsReadOnly();

    private EdicaoComparadaNaNota()
    {
    }

    /// <param name="usada">A edição usada na participação, que pode ser outra; nula quando nenhuma é válida.</param>
    internal static EdicaoComparadaNaNota Registrar(ParticipacaoNoCalculo participacao, Guid etapaId, EdicaoDoEnemComparada comparada, EdicaoDoEnemUsada? usada)
    {
        ArgumentNullException.ThrowIfNull(participacao);
        ArgumentNullException.ThrowIfNull(comparada);
        EdicaoComparadaNaNota edicao = new(comparada, usada?.EhDe(comparada) == true ? usada : null)
        {
            CalculoId = participacao.CalculoId,
            InscricaoId = participacao.InscricaoId,
            OfertaCursoOrigemId = participacao.OfertaCursoOrigemId,
            EtapaId = etapaId,
        };
        edicao._eliminacoes.AddRange(comparada.Eliminacoes.Select(eliminacao => EliminacaoNaEdicaoComparada.Registrar(edicao, eliminacao)));
        return edicao;
    }

    private EdicaoComparadaNaNota(EdicaoDoEnemComparada comparada, EdicaoDoEnemUsada? escolha)
    {
        EdicaoCodigo = comparada.Edicao.Edicao.Codigo;
        Situacao = SituacaoDe(comparada);
        ValorComparado = comparada.ValorComparado;
        ValorSemAcrescimo = comparada.Nota?.SemAcrescimo;
        NotasDasAreas = comparada.SemResultadoNoInep ? null : NotasDasAreasDoEnem.De(comparada.Edicao.Areas);
        FaltouARedacao = comparada.FaltouARedacao;
        Usada = escolha is not null;
        MotivoDaEscolha = escolha?.Motivo;
        AreaDoDesempate = escolha?.AreaQueDecidiu;
    }

    // A regra de falta também elimina a edição sem resultado, mas a causa que se informa é não ter resultado.
    internal static SituacaoDaEdicaoComparada SituacaoDe(EdicaoDoEnemComparada comparada) => comparada switch
    {
        { SemResultadoNoInep: true } => SituacaoDaEdicaoComparada.SemResultado,
        { Valida: true } => SituacaoDaEdicaoComparada.Valida,
        _ => SituacaoDaEdicaoComparada.Eliminada,
    };
}
