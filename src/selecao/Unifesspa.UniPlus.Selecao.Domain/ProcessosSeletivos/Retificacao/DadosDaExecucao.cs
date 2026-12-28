namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a execução do processo já fez e que a retificação compara com o documento novo, lido uma só vez, depois
/// da trava, no mesmo <see cref="Instante"/>. Quem monta os dados os calcula todos nesse instante: as regras nunca
/// leem o relógio nem o cadastro.
/// </summary>
public sealed record DadosDaExecucao
{
    /// <summary>O instante em que todos os dados foram lidos.</summary>
    public required DateTimeOffset Instante { get; init; }

    /// <summary>As fases e etapas da versão publicada vigente que já começaram, com a unidade publicada.</summary>
    public required FasesIniciadas FasesIniciadas { get; init; }

    /// <summary>Os itens do edital que já tiveram a primeira publicação (ato publicado, ou ainda pendente de confirmação). A fonte que não respondeu não vale "nada publicado": quem monta os dados a lê e deixa a falha propagar.</summary>
    public required IReadOnlySet<IdentidadeDoItemDoEdital> ItensPublicados { get; init; }

    public TimeZoneInfo FusoInstitucional { get; init; } = TimeZoneInfo.Utc;

    public IReadOnlyDictionary<CodigoDoFormulario, DateTimeOffset> PrazosVencidosAEncerrar { get; init; } = new Dictionary<CodigoDoFormulario, DateTimeOffset>();

    /// <summary>As bancas com designação registrada vigente ou futura.</summary>
    public IReadOnlySet<Guid> BancasComDesignacaoRegistrada { get; init; } = new HashSet<Guid>();

    /// <summary>As bancas com designação em montagem.</summary>
    public IReadOnlySet<Guid> BancasComDesignacaoEmMontagem { get; init; } = new HashSet<Guid>();

    /// <summary>Os atos praticados pelas bancas e nas etapas atendidas por elas.</summary>
    public AtosDasBancas AtosDasBancas { get; init; } = AtosDasBancas.Nenhum;

    /// <summary>
    /// Por banca, os números das portarias que têm pessoas da análise dela e não se aplicam a outra análise da mesma unidade
    /// que continue.
    /// </summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<string>> PortariasComPessoasPorBanca { get; init; } =
        new Dictionary<Guid, IReadOnlyList<string>>();

    /// <summary>
    /// Por oferta de curso (pela origem), as modalidades de concorrência (pela origem) em que alguma inscrição
    /// enviada concorre, na primeira e na segunda opção. O rascunho não conta.
    /// </summary>
    public IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> ModalidadesConcorridasPorOferta { get; init; } =
        new Dictionary<Guid, IReadOnlySet<Guid>>();

    /// <summary>Se há inscrição enviada no processo.</summary>
    public bool HaInscricaoEnviada { get; init; }

    /// <summary>Se há pedido de isenção da taxa feito.</summary>
    public bool HaPedidoDeIsencao { get; init; }
}
