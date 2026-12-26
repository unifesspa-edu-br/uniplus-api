namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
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

    /// <summary>Restaura as declarações opcionais guardadas para a banca.</summary>
    public void RestaurarDeclaracoes(DeclaracoesOpcionaisDaBanca declaracoes)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        DeclararDistribuicaoDosCadastros(declaracoes.Distribuicao);
        DeclararSessaoELiberacao(declaracoes.SessaoELiberacao.Sessao, declaracoes.SessaoELiberacao.Liberacao);
        DeclararImpedimentoDeQuemAvaliou(declaracoes.ImpedeQuemAvaliouDeJulgarORecurso);
        DeclararRedesignacao(declaracoes.PresidenciaPodeRedesignarAnalise, declaracoes.PresidenciaPodeRedesignarRecurso);
        DeclararBancaQueJulgaORecurso(declaracoes.BancaQueJulgaORecurso);
    }

    /// <summary>Consequência própria da ausência do candidato, quando declarada.</summary>
    public ConsequenciaDoDescumprimento? ConsequenciaDaAusencia { get; private set; }

    public DistribuicaoDosCadastrosDaBanca Distribuicao { get; private set; } = DistribuicaoDosCadastrosDaBanca.NaoDeclarada;

    public SessaoDaBanca? Sessao { get; private set; }

    public LiberacaoDaDeclaracaoDeParticipacao? Liberacao { get; private set; }

    public bool? ImpedeQuemAvaliouDeJulgarORecurso { get; private set; }

    public bool? PresidenciaPodeRedesignarAnalise { get; private set; }

    public bool? PresidenciaPodeRedesignarRecurso { get; private set; }

    public BancaQueJulgaORecurso? BancaQueJulgaORecurso { get; private set; }

    public void DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso? banca) => BancaQueJulgaORecurso = banca;

    public void DeclararRedesignacao(bool? analise, bool? recurso) =>
        (PresidenciaPodeRedesignarAnalise, PresidenciaPodeRedesignarRecurso) = (analise, recurso);

    public void DeclararImpedimentoDeQuemAvaliou(bool? impedeQuemAvaliouDeJulgarORecurso) =>
        ImpedeQuemAvaliouDeJulgarORecurso = impedeQuemAvaliouDeJulgarORecurso;

    public string? TipoDocumentoDoTermoCodigo { get; private set; }

    public Guid? TipoDocumentoDoTermoOrigemId { get; private set; }

    /// <summary>Recebe as declarações opcionais já conferidas.</summary>
    public void DeclararSessaoELiberacao(SessaoDaBanca? sessao, LiberacaoDaDeclaracaoDeParticipacao? liberacao)
    {
        Sessao = sessao;
        Liberacao = liberacao;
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

    /// <summary>
    /// Outra banca com as regras publicadas desta: a chave, o tipo e tudo o que o edital declara, com as categorias que ela julga.
    /// Só existe em memória, na leitura da configuração publicada; a chave repetida é o que leva a banca cadastrada às conferências
    /// da origem.
    /// </summary>
    internal BancaRequerida ComAsMesmasRegras(Guid id)
    {
        CategoriaJulgada[] categorias = [.. _candidatosAtendidos
            .Select(static categoria => CategoriaJulgada.Criar(categoria.CategoriaDocumentoOrigemId, categoria.Codigo, categoria.Nome))];
        BancaRequerida copia = ReconstruirDosDadosSalvos(Chave, id, Tipo, categorias, RegraDeDeliberacao, ConsequenciaDaAusencia);
        copia.DeclararDistribuicaoDosCadastros(Distribuicao);
        copia.DeclararSessaoELiberacao(Sessao, Liberacao);
        copia.DeclararImpedimentoDeQuemAvaliou(ImpedeQuemAvaliouDeJulgarORecurso);
        copia.DeclararRedesignacao(PresidenciaPodeRedesignarAnalise, PresidenciaPodeRedesignarRecurso);
        copia.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso);
        copia.TipoDocumentoDoTermoCodigo = TipoDocumentoDoTermoCodigo;
        copia.TipoDocumentoDoTermoOrigemId = TipoDocumentoDoTermoOrigemId;
        return copia;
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

    public Result DeclararDistribuicaoDosCadastros(decimal? limite, string? forma, string banca, string? criterio = null)
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(limite, forma, banca, criterio);
        if (resultado.IsFailure) return Result.ValidationFailure(resultado.Errors);

        DeclararDistribuicaoDosCadastros(resultado.Value!);
        return Result.Success();
    }

    internal void DeclararDistribuicaoDosCadastros(DistribuicaoDosCadastrosDaBanca distribuicao) =>
        Distribuicao = distribuicao;

    internal void RetificarRegraDeDeliberacao(RegraDeDeliberacao? regra) => RegraDeDeliberacao = regra;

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
        Distribuicao = declarada.Distribuicao;
        Sessao = declarada.Sessao;
        Liberacao = declarada.Liberacao;
        ImpedeQuemAvaliouDeJulgarORecurso = declarada.ImpedeQuemAvaliouDeJulgarORecurso;
        PresidenciaPodeRedesignarAnalise = declarada.PresidenciaPodeRedesignarAnalise;
        PresidenciaPodeRedesignarRecurso = declarada.PresidenciaPodeRedesignarRecurso;
        BancaQueJulgaORecurso = declarada.BancaQueJulgaORecurso;
        PosicaoNoTipo = declarada.PosicaoNoTipo;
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
