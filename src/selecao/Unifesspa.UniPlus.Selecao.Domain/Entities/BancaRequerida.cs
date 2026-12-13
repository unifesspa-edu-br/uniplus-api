namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma banca requerida por uma <see cref="FaseCronograma"/> (0..*) —
/// cópia (ADR-0061) do <c>TipoBanca</c> do módulo Configuração no momento em que foi vinculada
/// (<see cref="Tipo"/>), mais os <b>candidatos atendidos</b>, que dizem do que ela responde.
/// </summary>
/// <remarks>
/// <para>
/// Deriva de <see cref="EntityBase"/> puro (sem soft-delete), mesmo padrão de
/// <see cref="EtapaProcesso"/>: a configuração em rascunho é substituível por inteiro
/// (<see cref="ProcessoSeletivo.DefinirCronogramaFases"/>).
/// </para>
/// <para>
/// <b>O tipo sozinho nem sempre identifica a banca.</b> Uma mesma fase de análise
/// documental pode requerer duas bancas do mesmo tipo — uma que analisa critério de renda,
/// outra que analisa requisito étnico-racial para fins de cota —, e sem
/// <see cref="CandidatosAtendidos"/> as duas são a mesma linha repetida. Quando declará-los
/// é obrigatório é invariante da FASE, que enxerga todas as bancas de uma vez:
/// <see cref="ProcessosSeletivos.Cronograma.CandidatosAtendidosPelasBancas.Violacoes"/>.
/// </para>
/// </remarks>
public sealed class BancaRequerida : EntityBase, IBancaDoLugar<BancaRequerida>
{
    public ChaveLocal Chave { get; private set; }

    public Guid FaseCronogramaId { get; private set; }

    /// <summary>
    /// A posição da banca entre as do mesmo tipo na fase, a partir de 1, na ordem em que a fase as recebeu. Junto do código
    /// do tipo, é única na fase e é o que ordena as bancas.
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

    private readonly List<CategoriaJulgada> _candidatosAtendidos = [];

    /// <summary>
    /// As categorias de documento que esta banca julga (0..*) — vazio quando o tipo já
    /// identifica a banca sozinho dentro da fase.
    /// </summary>
    public IReadOnlyCollection<CategoriaJulgada> CandidatosAtendidos => _candidatosAtendidos.AsReadOnly();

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

    private BancaRequerida() { }

    public static BancaRequerida Criar(
        ChaveLocal chave,
        TipoDeBancaCopiado tipo,
        IReadOnlyList<CategoriaJulgada> candidatosAtendidos,
        RegraDeDeliberacao? regraDeDeliberacao = null,
        Guid? idDaBancaQueSubstitui = null,
        ConsequenciaDoDescumprimento? consequenciaDaAusencia = null) =>
        Montar(chave, Guid.CreateVersion7(), tipo, candidatosAtendidos, regraDeDeliberacao, idDaBancaQueSubstitui, consequenciaDaAusencia);

    /// <summary>Reconstrói a banca dos dados salvos no envelope, preservando o <see cref="EntityBase.Id"/> congelado.</summary>
    public static BancaRequerida ReconstruirDosDadosSalvos(
        ChaveLocal chave,
        Guid id,
        TipoDeBancaCopiado tipo,
        IReadOnlyList<CategoriaJulgada> candidatosAtendidos,
        RegraDeDeliberacao? regraDeDeliberacao = null,
        ConsequenciaDoDescumprimento? consequenciaDaAusencia = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A banca reconstruída deve declarar o Id congelado no envelope.", nameof(id));
        }

        return Montar(chave, id, tipo, candidatosAtendidos, regraDeDeliberacao, id, consequenciaDaAusencia);
    }

    private static BancaRequerida Montar(
        ChaveLocal chave,
        Guid id,
        TipoDeBancaCopiado tipo,
        IReadOnlyList<CategoriaJulgada> candidatosAtendidos,
        RegraDeDeliberacao? regraDeDeliberacao,
        Guid? idDaBancaQueSubstitui,
        ConsequenciaDoDescumprimento? consequenciaDaAusencia)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        ArgumentNullException.ThrowIfNull(candidatosAtendidos);

        BancaRequerida banca = new()
        {
            Id = id,
            Chave = chave,
            Tipo = tipo,
            RegraDeDeliberacao = regraDeDeliberacao,
            ConsequenciaDaAusencia = consequenciaDaAusencia,
            IdDaBancaQueSubstitui = idDaBancaQueSubstitui,
        };
        banca.AdotarCandidatosAtendidos(candidatosAtendidos);
        return banca;
    }

    private void AdotarCandidatosAtendidos(IReadOnlyList<CategoriaJulgada> candidatosAtendidos)
    {
        foreach (CategoriaJulgada categoria in candidatosAtendidos)
        {
            categoria.VincularBanca(Id);
            _candidatosAtendidos.Add(categoria);
        }
    }

    internal void VincularFase(Guid faseCronogramaId) => FaseCronogramaId = faseCronogramaId;

    void IBancaDoLugar<BancaRequerida>.PosicionarNoTipo(int posicaoNoTipo) => PosicaoNoTipo = posicaoNoTipo;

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
    /// Assume a declaração que substitui esta banca, preservando o <see cref="EntityBase.Id"/>. A cópia do tipo só é trocada
    /// quando o tipo muda. A categoria de mesmo código continua sendo a mesma linha, porque o par banca e código é único e
    /// sair e voltar sob ele colidiria dentro da mesma transação.
    /// </summary>
    void IBancaDoLugar<BancaRequerida>.AssumirDeclaracao(BancaRequerida declarada)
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
        ReconciliarCandidatosAtendidos(declarada._candidatosAtendidos);
    }

    private void ReconciliarCandidatosAtendidos(IReadOnlyList<CategoriaJulgada> declaradas)
    {
        List<CategoriaJulgada> vivas = [.. _candidatosAtendidos];
        List<CategoriaJulgada> mantidas = [.. declaradas.Select(declarada => ReaproveitarOuAdotar(vivas, declarada))];

        _candidatosAtendidos.Clear();
        AdotarCandidatosAtendidos(mantidas);
    }

    private static CategoriaJulgada ReaproveitarOuAdotar(List<CategoriaJulgada> vivas, CategoriaJulgada declarada)
    {
        CategoriaJulgada? viva = vivas.Find(candidata => string.Equals(candidata.Codigo, declarada.Codigo, StringComparison.Ordinal));
        if (viva is null)
        {
            return declarada;
        }

        vivas.Remove(viva);
        viva.AssumirOrigem(declarada);

        return viva;
    }

    /// <summary>
    /// Os códigos dos candidatos atendidos, sem repetição e em ordem canônica — a forma pela
    /// qual dois conjuntos de candidatos atendidos são comparados.
    /// </summary>
    /// <remarks>
    /// A comparação é por <b>código</b>, não pelo id de origem: o código é a chave natural
    /// da categoria no cadastro e é o que o operador lê no edital publicado. Ordenar e
    /// deduplicar aqui é o que faz "mesmo conjunto declarado em outra ordem" contar como o
    /// mesmo conjunto — que é o caso que a distinção entre bancas do mesmo tipo precisa
    /// recusar.
    /// </remarks>
    internal IReadOnlyList<string> ChaveDosCandidatosAtendidos() =>
        [.. _candidatosAtendidos
            .Select(static c => c.Codigo)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    Guid? IBancaDoLugar<BancaRequerida>.IdDaBancaQueSubstitui => IdDaBancaQueSubstitui;
}
