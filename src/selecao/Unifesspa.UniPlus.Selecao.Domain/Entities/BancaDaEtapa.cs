namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma banca que a <see cref="EtapaProcesso"/> requer (0..*) — cópia do <c>TipoBanca</c> do
/// cadastro (<see cref="Tipo"/>), no mesmo desenho de <see cref="BancaRequerida"/> um nível acima.
/// </summary>
/// <remarks>
/// Existe porque quem julga é declarado por etapa, não pela fase inteira: na habilitação, a
/// banca de heteroidentificação julga a etapa de cota racial e a banca biopsicossocial
/// julga a de laudo — duas bancas distintas dentro da mesma fase, que um vínculo no nível
/// da fase não separa.
/// </remarks>
public sealed class BancaDaEtapa : EntityBase, IBancaDoLugar<BancaDaEtapa>
{
    public ChaveLocal Chave { get; private set; }

    public Guid EtapaProcessoId { get; private set; }

    /// <summary>
    /// A posição da banca entre as do mesmo tipo na etapa, a partir de 1, na ordem em que a etapa as recebeu. Junto do código
    /// do tipo, é única na etapa e é o que ordena as bancas.
    /// </summary>
    public int PosicaoNoTipo { get; private set; }

    /// <summary>O id da banca já gravada que esta declaração substitui; ausente quando a banca é nova.</summary>
    private Guid? IdDaBancaQueSubstitui { get; init; }

    /// <summary>
    /// O tipo de banca copiado do cadastro: o código, o papel, as marcas e os tipos de decisão que ele julga. Cada banca é
    /// julgada pela própria cópia, mantida enquanto o tipo dela não muda.
    /// </summary>
    public TipoDeBancaCopiado Tipo { get; private set; } = null!;

    /// <summary>Como a banca é composta e delibera; ausente enquanto o rascunho não a declara.</summary>
    public RegraDeDeliberacao? RegraDeDeliberacao { get; private set; }

    /// <summary>Se a banca declarou as modalidades da convocação que atende; sem a declaração, atende o público inteiro.</summary>
    public bool FiltroDeModalidadesDeclarado { get; private set; }

    private readonly List<ModalidadeDaConvocacaoCopiada> _modalidadesDaConvocacao = [];

    /// <summary>As modalidades da convocação que a banca atende, quando declaradas; declarado e vazio, nenhuma.</summary>
    public IReadOnlyCollection<ModalidadeDaConvocacaoCopiada> ModalidadesDaConvocacao => _modalidadesDaConvocacao.AsReadOnly();

    internal FiltroDeModalidades Filtro => FiltroDeModalidades.De(FiltroDeModalidadesDeclarado, _modalidadesDaConvocacao);

    private readonly List<ItemDeConferencia> _itensDeConferencia = [];

    /// <summary>Os itens que a banca de conferência verifica, na ordem declarada.</summary>
    public IReadOnlyCollection<ItemDeConferencia> ItensDeConferencia => _itensDeConferencia.AsReadOnly();

    /// <summary>Declara os itens de conferência da banca, substituindo os que ela já tem; o item de mesma chave continua sendo a mesma linha.</summary>
    public void DeclararItensDeConferencia(IReadOnlyList<ItemDeConferencia> itens)
    {
        ArgumentNullException.ThrowIfNull(itens);

        ItensDeConferenciaDaBanca.Reconciliar(_itensDeConferencia, itens);
    }

    /// <summary>Consequência própria da ausência do candidato, quando declarada.</summary>
    public ConsequenciaDoDescumprimento? ConsequenciaDaAusencia { get; private set; }

    public int? LimiteDeCadastrosPorAvaliador { get; private set; }

    public FormaDeAtribuicaoAosAvaliadores? FormaDeAtribuicaoAosAvaliadores { get; private set; }

    public string? TipoDocumentoDoTermoCodigo { get; private set; }

    public Guid? TipoDocumentoDoTermoOrigemId { get; private set; }
    /// <summary>Forma declarada para a sessão da banca.</summary>
    public string? FormaDaSessao { get; private set; }

    /// <summary>Local da sessão presencial.</summary>
    public string? LocalDaSessao { get; private set; }

    /// <summary>Endereço institucional da videoconferência.</summary>
    public string? EnderecoInstitucionalDaSessao { get; private set; }

    /// <summary>Instante UTC que libera a declaração de participação.</summary>
    public DateTimeOffset? DataDeLiberacaoDaDeclaracao { get; private set; }

    /// <summary>Substitui as declarações opcionais após conferir suas regras independentes.</summary>
    public IReadOnlyList<FieldError> DeclararSessaoELiberacao(FormaDaSessaoDeclarada? sessao, LiberacaoDaDeclaracaoDeclarada? liberacao, string campo)
    {
        IReadOnlyList<FieldError> erros = DeclaracoesDaSessaoEDaLiberacao.Violacoes(sessao, liberacao, campo);
        if (erros.Count > 0)
        {
            return erros;
        }

        FormaDaSessao = sessao?.Forma;
        LocalDaSessao = sessao?.Local;
        EnderecoInstitucionalDaSessao = DeclaracoesDaSessaoEDaLiberacao.NormalizarEndereco(sessao?.EnderecoInstitucional);
        DataDeLiberacaoDaDeclaracao = liberacao is null ? null : DeclaracoesDaSessaoEDaLiberacao.TentarLerData(liberacao.Data, out DateTimeOffset data) ? data : null;
        return erros;
    }

    private BancaDaEtapa() { }

    public static BancaDaEtapa Criar(
        ChaveLocal chave,
        TipoDeBancaCopiado tipo,
        RegraDeDeliberacao? regraDeDeliberacao = null,
        Guid? idDaBancaQueSubstitui = null,
        ConsequenciaDoDescumprimento? consequenciaDaAusencia = null) =>
        Montar(chave, Guid.CreateVersion7(), tipo, regraDeDeliberacao, idDaBancaQueSubstitui, consequenciaDaAusencia);

    /// <summary>Reconstrói a banca dos dados salvos no envelope, preservando o <see cref="EntityBase.Id"/> congelado.</summary>
    public static BancaDaEtapa ReconstruirDosDadosSalvos(ChaveLocal chave, Guid id, TipoDeBancaCopiado tipo, RegraDeDeliberacao? regraDeDeliberacao = null, ConsequenciaDoDescumprimento? consequenciaDaAusencia = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A banca reconstruída deve declarar o Id congelado no envelope.", nameof(id));
        }

        return Montar(chave, id, tipo, regraDeDeliberacao, id, consequenciaDaAusencia);
    }

    private static BancaDaEtapa Montar(ChaveLocal chave, Guid id, TipoDeBancaCopiado tipo, RegraDeDeliberacao? regraDeDeliberacao, Guid? idDaBancaQueSubstitui, ConsequenciaDoDescumprimento? consequenciaDaAusencia)
    {
        ArgumentNullException.ThrowIfNull(tipo);

        return new BancaDaEtapa
        {
            Id = id,
            Chave = chave,
            Tipo = tipo,
            RegraDeDeliberacao = regraDeDeliberacao,
            ConsequenciaDaAusencia = consequenciaDaAusencia,
            IdDaBancaQueSubstitui = idDaBancaQueSubstitui,
        };
    }

    /// <summary>Declara as modalidades da convocação que a banca atende; lista vazia declara nenhuma. Sem esta chamada, a banca atende todas.</summary>
    public void DeclararModalidades(IReadOnlyList<ModalidadeDaConvocacaoCopiada> modalidades)
    {
        ArgumentNullException.ThrowIfNull(modalidades);

        FiltroDeModalidadesDeclarado = true;
        ModalidadesDaBanca.Reconciliar(_modalidadesDaConvocacao, modalidades);
    }

    internal void RecopiarModalidades(IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada> vivas)
    {
        ModalidadesDaBanca.RecopiarOrigens(_modalidadesDaConvocacao, vivas);
        ItensDeConferenciaDaBanca.RecopiarModalidades(_itensDeConferencia, vivas);
    }

    public Result DeclararDistribuicaoDosCadastros(decimal? limite, string? forma, string banca)
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(limite, forma, banca);
        if (resultado.IsFailure) return Result.ValidationFailure(resultado.Errors);

        LimiteDeCadastrosPorAvaliador = resultado.Value!.LimiteDeCadastrosPorAvaliador;
        FormaDeAtribuicaoAosAvaliadores = resultado.Value.FormaDeAtribuicaoAosAvaliadores;
        return Result.Success();
    }

    /// <summary>
    /// Assume a declaração que substitui esta banca, preservando o <see cref="EntityBase.Id"/>: a banca que continua
    /// declarada continua sendo a mesma linha, a cópia do tipo só é trocada quando o tipo muda, e é a posição no tipo que a ordena.
    /// </summary>
    void IBancaDoLugar<BancaDaEtapa>.AssumirDeclaracao(BancaDaEtapa declarada)
    {
        ArgumentNullException.ThrowIfNull(declarada);

        Tipo = Tipo.OrigemId == declarada.Tipo.OrigemId ? Tipo : declarada.Tipo;
        RegraDeDeliberacao = declarada.RegraDeDeliberacao;
        ConsequenciaDaAusencia = declarada.ConsequenciaDaAusencia;
        LimiteDeCadastrosPorAvaliador = declarada.LimiteDeCadastrosPorAvaliador;
        FormaDeAtribuicaoAosAvaliadores = declarada.FormaDeAtribuicaoAosAvaliadores;
        FormaDaSessao = declarada.FormaDaSessao;
        LocalDaSessao = declarada.LocalDaSessao;
        EnderecoInstitucionalDaSessao = declarada.EnderecoInstitucionalDaSessao;
        DataDeLiberacaoDaDeclaracao = declarada.DataDeLiberacaoDaDeclaracao;
        PosicaoNoTipo = declarada.PosicaoNoTipo;
        FiltroDeModalidadesDeclarado = declarada.FiltroDeModalidadesDeclarado;
        ModalidadesDaBanca.Reconciliar(_modalidadesDaConvocacao, declarada._modalidadesDaConvocacao);
        ItensDeConferenciaDaBanca.Reconciliar(_itensDeConferencia, [.. declarada._itensDeConferencia]);
    }

    void IBancaDoLugar<BancaDaEtapa>.PosicionarNoTipo(int posicaoNoTipo) => PosicaoNoTipo = posicaoNoTipo;

    internal void VincularEtapa(Guid etapaProcessoId) => EtapaProcessoId = etapaProcessoId;

    Guid? IBancaDoLugar<BancaDaEtapa>.IdDaBancaQueSubstitui => IdDaBancaQueSubstitui;
}
