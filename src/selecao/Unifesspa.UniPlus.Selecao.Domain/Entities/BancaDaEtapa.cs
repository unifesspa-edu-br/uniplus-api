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

    /// <summary>
    /// Outra banca com as regras publicadas desta: a chave, o tipo e tudo o que o edital declara. Só existe em memória, na
    /// leitura da configuração publicada; a chave repetida é o que leva a banca cadastrada às conferências da origem.
    /// </summary>
    internal BancaDaEtapa ComAsMesmasRegras(Guid id)
    {
        BancaDaEtapa copia = ReconstruirDosDadosSalvos(Chave, id, Tipo, RegraDeDeliberacao, ConsequenciaDaAusencia);
        copia.DeclararDistribuicaoDosCadastros(Distribuicao);
        copia.DeclararSessaoELiberacao(Sessao, Liberacao);
        copia.DeclararImpedimentoDeQuemAvaliou(ImpedeQuemAvaliouDeJulgarORecurso);
        copia.DeclararRedesignacao(PresidenciaPodeRedesignarAnalise, PresidenciaPodeRedesignarRecurso);
        copia.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso);
        copia.TipoDocumentoDoTermoCodigo = TipoDocumentoDoTermoCodigo;
        copia.TipoDocumentoDoTermoOrigemId = TipoDocumentoDoTermoOrigemId;
        return copia;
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
    /// Assume a declaração que substitui esta banca, preservando o <see cref="EntityBase.Id"/>: a banca que continua
    /// declarada continua sendo a mesma linha, a cópia do tipo só é trocada quando o tipo muda, e é a posição no tipo que a ordena.
    /// </summary>
    void IBancaDoLugar<BancaDaEtapa>.AssumirDeclaracao(BancaDaEtapa declarada)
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
    }

    void IBancaDoLugar<BancaDaEtapa>.PosicionarNoTipo(int posicaoNoTipo) => PosicaoNoTipo = posicaoNoTipo;

    internal void VincularEtapa(Guid etapaProcessoId) => EtapaProcessoId = etapaProcessoId;

    Guid? IBancaDoLugar<BancaDaEtapa>.IdDaBancaQueSubstitui => IdDaBancaQueSubstitui;
}
