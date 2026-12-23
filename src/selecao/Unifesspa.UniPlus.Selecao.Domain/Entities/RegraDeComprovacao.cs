namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Regra que define como uma exigência documental é comprovada.</summary>
public sealed class RegraDeComprovacao : EntityBase, IParteDoProcesso
{
    public const int QuantidadeMinimaPadrao = 1;
    public const int QuantidadeMaximaDeApresentacoes = 366;
    private readonly List<RegraDeComprovacao> _itens = [];
    private readonly List<BaseLegalDaComprovacao> _basesLegais = [];

    public Guid ProcessoSeletivoId { get; private set; }
    public Guid? RegraQueContemId { get; private set; }
    public int Ordem { get; private set; }
    public FormaDeComprovacao Forma { get; private set; }
    public Guid? DocumentoExigidoId { get; private set; }
    public DocumentoExigido? DocumentoExigido { get; private set; }
    public int? QuantidadeMinima { get; private set; }
    public ConsequenciaDoDescumprimento? ConsequenciaDoDescumprimento { get; private set; }
    public DistincaoDasApresentacoes? Distincao { get; private set; }

    /// <summary>Grupo do formulário a cujos registros a regra se aplica (ADR-0138).</summary>
    public string? GrupoDoFormularioParaRepeticao { get; private set; }
    public IReadOnlyList<RegraDeComprovacao> Itens => [.. OrdemDaConfiguracao.RegrasDeComprovacao(_itens)];
    public IReadOnlyCollection<BaseLegalDaComprovacao> BasesLegais => _basesLegais.AsReadOnly();

    private RegraDeComprovacao() { }

    private RegraDeComprovacao(Guid? id)
    {
        if (id is { } congelado)
        {
            Id = congelado;
        }
    }

    public static Result<RegraDeComprovacao> CriarRegraDeDocumento(
        DocumentoExigido documentoExigido, int ordem, int? quantidadeMinima = null,
        CriterioDeDistincaoDasApresentacoes? criterioDeDistincao = null, DateOnly? dataReferencia = null,
        IReadOnlyList<string>? ocorrenciasEsperadas = null, string? grupoDoFormularioParaRepeticao = null)
    {
        ArgumentNullException.ThrowIfNull(documentoExigido);
        int quantidade = quantidadeMinima ?? QuantidadeMinimaPadrao;
        ArgumentOutOfRangeException.ThrowIfNegative(ordem);
        DomainError? recusa = RecusaDaQuantidadeDeApresentacoes(quantidade);
        Result<DistincaoDasApresentacoes?> distincao = DistincaoDasApresentacoes.Declarar(criterioDeDistincao, dataReferencia, ocorrenciasEsperadas, quantidade);
        List<FieldError> recusas = recusa is null ? [] : [new("quantidadeMinima", recusa)];
        recusas.AddRange(distincao.Errors);
        return recusas.Count > 0 ? Result<RegraDeComprovacao>.ValidationFailure(recusas)
            : Result<RegraDeComprovacao>.Success(NovaRegraDeDocumento(documentoExigido, ordem, quantidade, distincao.Value, grupoDoFormularioParaRepeticao?.Trim()));
    }

    internal static DomainError? RecusaDaQuantidadeDeApresentacoes(int quantidade) =>
        quantidade < 1 || quantidade > QuantidadeMaximaDeApresentacoes
            ? new("RegraDeComprovacao.QuantidadeMinimaDeApresentacoesInvalida",
                $"A quantidade mínima de apresentações deste documento está fora dos limites. Informe um valor entre 1 e {QuantidadeMaximaDeApresentacoes}.") : null;

    private static RegraDeComprovacao NovaRegraDeDocumento(
        DocumentoExigido documento, int ordem, int? quantidadeMinima, DistincaoDasApresentacoes? distincao, string? grupoDoFormularioParaRepeticao) => new()
        {
            Forma = FormaDeComprovacao.Documento,
            Ordem = ordem,
            DocumentoExigidoId = documento.Id,
            DocumentoExigido = documento,
            QuantidadeMinima = quantidadeMinima,
            Distincao = distincao,
            GrupoDoFormularioParaRepeticao = grupoDoFormularioParaRepeticao,
        };

    public static Result<RegraDeComprovacao> CriarGrupo(
        CombinacaoDoGrupo declaracao, int ordem, IReadOnlyList<BaseLegalDaComprovacao> basesLegais,
        IReadOnlyList<RegraDeComprovacao> itens, string? grupoDoFormularioParaRepeticao = null)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        ArgumentNullException.ThrowIfNull(basesLegais);
        ArgumentNullException.ThrowIfNull(itens);
        ConferirFormaDoGrupo(declaracao.Forma);
        ArgumentOutOfRangeException.ThrowIfNegative(ordem);
        Result<CombinacaoDoGrupo> combinacao = CombinacaoDoGrupo.Declarar(declaracao.Forma, declaracao.QuantidadeMinima, declaracao.ConsequenciaDoDescumprimento, itens.Count, basesLegais.Count > 0);
        List<FieldError> recusas = [.. ComposicaoDoGrupo.Recusas(itens, grupoDoFormularioParaRepeticao), .. combinacao.Errors];
        return recusas.Count > 0 ? Result<RegraDeComprovacao>.ValidationFailure(recusas)
            : Result<RegraDeComprovacao>.Success(NovoGrupo(ordem, combinacao.Value!, basesLegais, itens, grupoDoFormularioParaRepeticao?.Trim()));
    }

    /// <summary>Confere as relações entre os itens já montados de um grupo.</summary>
    public static IReadOnlyList<FieldError> ConferirComposicao(IReadOnlyList<RegraDeComprovacao> itens, string? grupoDoFormularioParaRepeticao)
    {
        ArgumentNullException.ThrowIfNull(itens);
        return ComposicaoDoGrupo.Recusas(itens, grupoDoFormularioParaRepeticao);
    }

    private static void ConferirFormaDoGrupo(FormaDeComprovacao forma)
    {
        if (forma is not (FormaDeComprovacao.TodosOsItens or FormaDeComprovacao.QuantidadeMinimaDeItens))
        {
            throw new ArgumentOutOfRangeException(nameof(forma), "A forma do grupo deve exigir todos os itens ou uma quantidade mínima.");
        }
    }

    private static RegraDeComprovacao NovoGrupo(
        int ordem, CombinacaoDoGrupo combinacao, IReadOnlyList<BaseLegalDaComprovacao> basesLegais,
        IReadOnlyList<RegraDeComprovacao> itens, string? grupoDoFormularioParaRepeticao, Guid? id = null)
    {
        RegraDeComprovacao regra = new(id)
        {
            Forma = combinacao.Forma,
            Ordem = ordem,
            QuantidadeMinima = combinacao.QuantidadeMinima,
            ConsequenciaDoDescumprimento = CatalogoDe<ConsequenciaDoDescumprimento>.TentarObter(combinacao.ConsequenciaDoDescumprimento, out ConsequenciaDoDescumprimento valor) ? valor : null,
            GrupoDoFormularioParaRepeticao = grupoDoFormularioParaRepeticao,
        };
        regra.VincularItensEBasesLegais(itens, basesLegais);
        return regra;
    }

    private void VincularItensEBasesLegais(IReadOnlyList<RegraDeComprovacao> itens, IReadOnlyList<BaseLegalDaComprovacao> basesLegais)
    {
        foreach (RegraDeComprovacao item in itens)
        {
            item.VincularPai(Id);
            _itens.Add(item);
        }
        foreach (BaseLegalDaComprovacao baseLegal in basesLegais)
        {
            baseLegal.VincularRegraDeComprovacao(Id);
            _basesLegais.Add(baseLegal);
        }
    }

    /// <summary>Restaura uma regra de documento com identidade e parâmetros conferidos no envelope.</summary>
    public static RegraDeComprovacao ReidratarRegraDeDocumento(
        Guid id, int ordem, DocumentoExigido documentoExigido, int? quantidadeMinima,
        DistincaoDasApresentacoes? distincao, string? grupoDoFormularioParaRepeticao)
    {
        ArgumentNullException.ThrowIfNull(documentoExigido);
        ConferirIdCongelado(id);
        return new()
        {
            Id = id,
            Forma = FormaDeComprovacao.Documento,
            Ordem = ordem,
            DocumentoExigidoId = documentoExigido.Id,
            DocumentoExigido = documentoExigido,
            QuantidadeMinima = quantidadeMinima,
            Distincao = distincao,
            GrupoDoFormularioParaRepeticao = grupoDoFormularioParaRepeticao
        };
    }

    /// <summary>Repõe um grupo com identidade e parâmetros já conferidos na leitura do envelope.</summary>
    public static RegraDeComprovacao ReidratarGrupo(
        Guid id, int ordem, CombinacaoDoGrupo combinacao, IReadOnlyList<BaseLegalDaComprovacao> basesLegais,
        IReadOnlyList<RegraDeComprovacao> itens, string? grupoDoFormularioParaRepeticao)
    {
        ArgumentNullException.ThrowIfNull(combinacao);
        ArgumentNullException.ThrowIfNull(basesLegais);
        ArgumentNullException.ThrowIfNull(itens);
        ConferirIdCongelado(id);
        return NovoGrupo(ordem, combinacao, basesLegais, itens, grupoDoFormularioParaRepeticao, id);
    }

    private static void ConferirIdCongelado(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A regra publicada deve ter um identificador.", nameof(id));
        }
    }

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId)
    {
        ProcessoSeletivoId = processoSeletivoId;
        foreach (RegraDeComprovacao item in _itens)
        {
            ((IParteDoProcesso)item).VincularProcesso(processoSeletivoId);
        }
    }

    internal void VincularPai(Guid regraQueContemId) => RegraQueContemId = regraQueContemId;

    public IEnumerable<RegraDeComprovacao> EnumerarRegraEItens()
    {
        yield return this;
        foreach (RegraDeComprovacao item in Itens)
        {
            foreach (RegraDeComprovacao regraContida in item.EnumerarRegraEItens())
            {
                yield return regraContida;
            }
        }
    }

    public Guid? FaseComum() => Forma == FormaDeComprovacao.Documento ? DocumentoExigido?.ExigidoNaFaseId : ComposicaoDoGrupo.FaseComumDosItens(_itens);

    /// <summary>
    /// O formulário que entrega a regra: o do documento, ou o que todos os itens do grupo têm em comum. Falso quando os
    /// itens do grupo são de formulários diferentes; o formulário é nulo só no grupo sem itens.
    /// </summary>
    public bool TentarFormularioComum(out CodigoDoFormulario? formulario)
    {
        if (Forma == FormaDeComprovacao.Documento)
        {
            formulario = DocumentoExigido?.FormularioCodigo;
            return true;
        }

        return TentarFormularioComumDosItens(_itens, out formulario);
    }

    internal static bool TentarFormularioComumDosItens(IReadOnlyList<RegraDeComprovacao> itens, out CodigoDoFormulario? formulario)
    {
        formulario = null;
        if (itens.Count == 0)
        {
            return true;
        }

        if (!itens[0].TentarFormularioComum(out formulario))
        {
            return false;
        }

        CodigoDoFormulario? comum = formulario;
        return itens.Skip(1).All(item => item.TentarFormularioComum(out CodigoDoFormulario? doItem) && doItem == comum);
    }

    /// <summary>
    /// Se as apresentações do documento alcançam a quantidade e a distinção pedidas, só entre as da ocorrência quando ela é informada.
    /// Não diz se a exigência se aplica à pessoa candidata.
    /// </summary>
    internal bool AtendidaPor(IReadOnlyList<ApresentacaoDocumento> apresentacoes, string? ocorrenciaId)
    {
        int quantidade = QuantidadeMinima ?? QuantidadeMinimaPadrao;
        List<ApresentacaoDocumento> distintas = [.. apresentacoes.Where(a => ocorrenciaId is null || a.OcorrenciaId == ocorrenciaId).DistinctBy(static a => a.Id)];
        return Distincao?.AtendidaPor(distintas, quantidade) ?? distintas.Count >= quantidade;
    }

    public bool DeterminaResultado() => Forma == FormaDeComprovacao.QuantidadeMinimaDeItens && ConsequenciaDoDescumprimento is { } c && c.MudaOResultado();

    public IEnumerable<BaseLegalDaComprovacao> BasesLegaisResolvidas() => _basesLegais.Where(static b => b.Situacao == StatusBaseLegal.Resolvido);

    public bool PodeAlcancarModalidade(string modalidadeCodigo, DadosDeModalidade dadosDeModalidade)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modalidadeCodigo);
        return Forma == FormaDeComprovacao.Documento ? DocumentoExigido?.PodeAlcancarModalidade(modalidadeCodigo, dadosDeModalidade) ?? false
            : _itens.Any(item => item.PodeAlcancarModalidade(modalidadeCodigo, dadosDeModalidade));
    }

    public bool SoSeAplicaComDadoVerdadeiro(string codigoDoDado) =>
        Forma == FormaDeComprovacao.Documento ? DocumentoExigido?.SoSeAplicaComDadoVerdadeiro(codigoDoDado) ?? false
            : _itens.Count > 0 && _itens.All(item => item.SoSeAplicaComDadoVerdadeiro(codigoDoDado));
}
