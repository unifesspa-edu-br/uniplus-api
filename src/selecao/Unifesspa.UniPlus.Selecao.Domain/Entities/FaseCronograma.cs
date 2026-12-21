namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Collections.Frozen;

using Enums;

using Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;

using ValueObjects;

/// <summary>
/// Uma fase do cronograma de um <see cref="ProcessoSeletivo"/>: o eixo <b>temporal</b> do certame
/// (período, ordem, unidade responsável, o que a fase publica), distinto do eixo de <b>pontuação</b>
/// (<see cref="EtapaProcesso"/>). Snapshot-copy (ADR-0061) de uma <c>TipoFase</c> de Configuração,
/// sem FK para o cadastro vivo.
/// </summary>
/// <remarks>
/// Deriva de <see cref="EntityBase"/> puro (sem soft delete): a configuração em rascunho é substituível
/// por inteiro (<see cref="ProcessoSeletivo.DefinirCronogramaFases"/>). O que a fase publica é declarado
/// em <see cref="Produtos"/>, e que o papel só caiba em ato que é resultado no catálogo é I/O, da
/// Application (ADR-0042). O ciclo recursal fecha dentro da própria fase: o preliminar de um tipo de ato
/// exige o definitivo do mesmo tipo nela.
/// </remarks>
public sealed class FaseCronograma : EntityBase, IParteDoProcesso, IPeriodoDaFase
{
    public const int CodigoMaxLength = 60;

    public const int TipoFaseNomeMaxLength = 200;

    public ChaveLocal Chave { get; private set; }

    public Guid ProcessoSeletivoId { get; private set; }

    /// <summary>Posição do certame na linha do tempo, única dentro do cronograma.</summary>
    public int Ordem { get; private set; }

    /// <summary>Se a fase acontece no mesmo momento da fase que a antecede na lista; a fase sem a marca acontece depois dela.</summary>
    public bool NoMesmoMomentoDaAnterior { get; private set; }

    /// <summary>Referência temporal própria da fase, quando declarada.</summary>
    public ReferenciaTemporalDados? ReferenciaTemporalDosDados { get; private set; }

    /// <summary>Id (Guid v7) da <c>TipoFase</c> viva de origem, no momento do congelamento.</summary>
    public Guid TipoFaseOrigemId { get; private set; }

    /// <summary>Código canônico congelado (ex.: <c>"HOMOLOGACAO_INSCRICOES"</c>).</summary>
    public string Codigo { get; private set; } = string.Empty;

    public string TipoFaseNome { get; private set; } = string.Empty;

    public CitacaoDaFase Citacao => new(TipoFaseNome);

    /// <summary>A unidade responsável, opcional no rascunho e exigida na publicação.</summary>
    public UnidadeResponsavelSnapshot? UnidadeResponsavel { get; private set; }

    /// <summary>Quando a data da fase é fixada (no edital ou na execução); decide a obrigatoriedade do período.</summary>
    public OrigemDataFase OrigemData { get; private set; }

    /// <summary>Se a fase agrupa etapas pontuadas: bicondicional com a existência de etapa.</summary>
    public bool AgrupaEtapas { get; private set; }

    public bool PermitePedidoDeReenvio { get; private set; }

    public string? EtapaDePreAnaliseChave { get; private set; }

    /// <summary>Se a fase coleta inscrição; decide o piso mínimo quando <see cref="OrigemCandidatos.InscricaoPropria"/>.</summary>
    public bool ColetaInscricao { get; private set; }

    /// <summary>Se a fase abre o período de pedido de isenção da taxa.</summary>
    public bool ColetaSolicitacaoIsencao { get; private set; }

    /// <summary>Se a fase se repete em chamadas; o edital exige nela ao menos um formulário obrigatório.</summary>
    public bool OrganizadaEmChamadas { get; private set; }

    /// <summary>Início do período, sempre em UTC (<c>Offset</c> zero).</summary>
    public DateTimeOffset? Inicio { get; private set; }

    /// <summary>Fim do período, sempre em UTC (<c>Offset</c> zero).</summary>
    public DateTimeOffset? Fim { get; private set; }

    private List<string>? _codigosDosAssinantes;

    internal AssinantesDaFase? Assinantes => _codigosDosAssinantes is { Count: > 0 } codigos ? AssinantesDaFase.Criar(codigos) : null;

    private readonly List<TipoMotivoDeDecisao> _tiposDeDecisao = [];

    /// <summary>Os tipos de decisão que a fase declara produzir, em ordem alfabética ordinal e sem repetição.</summary>
    public IReadOnlyList<TipoMotivoDeDecisao> TiposDeDecisao => _tiposDeDecisao.AsReadOnly();

    /// <summary>A regra de homologação das inscrições que a fase declara; ausente quando a fase não homologa.</summary>
    public RegraDeHomologacaoDasInscricoes? RegraDeHomologacao { get; private set; }

    /// <summary>
    /// Se a fase declara ao menos um produto com papel: decide o piso mínimo havendo vagas e é
    /// pré-condição de recurso.
    /// </summary>
    public bool ProduzResultado => CicloRecursal.ProduzResultado(ParesDeAto());

    /// <summary>Abre ciclo recursal: publica ao menos um resultado preliminar.</summary>
    internal bool PublicaResultadoPreliminar => CicloRecursal.PublicaComPapel(ParesDeAto(), PapelDaPublicacaoPrevista.Preliminar);

    /// <summary>Encerra ciclo recursal: publica ao menos um resultado definitivo.</summary>
    internal bool PublicaResultadoDefinitivo => CicloRecursal.PublicaComPapel(ParesDeAto(), PapelDaPublicacaoPrevista.Definitivo);

    private IEnumerable<(string AtoCodigo, PapelDaPublicacaoPrevista? Papel)> ParesDeAto() =>
        _produtos.Select(static p => (p.AtoCodigo, p.Papel));

    /// <summary>Presença = a fase admite recurso (0..1).</summary>
    public RegraRecursoFase? RegraRecurso { get; private set; }

    private readonly List<ProdutoDaFase> _produtos = [];

    /// <summary>Tudo o que a fase publica, com o papel de cada publicação (0..*).</summary>
    public IReadOnlyCollection<ProdutoDaFase> Produtos => _produtos.AsReadOnly();

    private readonly List<BancaRequerida> _bancasRequeridas = [];

    /// <summary>As bancas que a fase requer (0..*), em ordem canônica: a posição de cada uma é a que as recusas apontam em <c>bancasRequeridas[p]</c>.</summary>
    public IReadOnlyCollection<BancaRequerida> BancasRequeridas => [.. OrdemDaConfiguracao.BancasDaFase(_bancasRequeridas)];

    private FaseCronograma() { }

    /// <summary>
    /// Cria uma fase do cronograma validando as invariantes locais (período × <see cref="OrigemData"/>,
    /// produtos × parecer × regra de recurso). Unicidade de ordem e de origem, precedência entre fases e
    /// bicondicional fase × etapa são da raiz (<see cref="ProcessoSeletivo.DefinirCronogramaFases"/>).
    /// </summary>
    /// <remarks>
    /// Os valores são conferidos antes de qualquer filha ser vinculada: numa criação recusada, produtos,
    /// bancas e regra de recurso continuam sem fase. As mensagens citam o código como chegou, sem aparar.
    /// </remarks>
    public static Result<FaseCronograma> Criar(
        ChaveLocal chave,
        OrigemDoTipoDeFase origem,
        DecisoesDeCronogramaDaFase cronograma,
        PublicacoesDaFase publicacoes,
        IReadOnlyList<BancaRequerida> bancasRequeridas,
        IReadOnlyList<string>? assinantes = null)
    {
        ConferenciaDaDeclaracaoDaFase.ExigirDeclaracaoPresente(origem, cronograma, publicacoes, bancasRequeridas);
        ConferenciaDaDeclaracaoDaFase.ExigirValoresDeCriacao(cronograma.Ordem, origem.OrigemId, origem.OrigemData);

        List<FieldError> violacoes = ConferenciaDaDeclaracaoDaFase.Violacoes(origem, cronograma, publicacoes, bancasRequeridas, FrozenSet<string>.Empty);
        if (violacoes.Count > 0)
        {
            return Result<FaseCronograma>.ValidationFailure(violacoes);
        }

        return Result<FaseCronograma>.Success(Adotar(chave, origem, cronograma, publicacoes, bancasRequeridas, assinantes));
    }

    /// <summary>
    /// Adota a declaração de um documento lido como a fase está declarada, <b>sem conferi-la</b>: a recusa da declaração é do
    /// congelamento, que a lê pela <see cref="Declaracao()"/>. A fase nasce com identidade nova.
    /// </summary>
    internal static FaseCronograma Adotar(
        ChaveLocal chave,
        OrigemDoTipoDeFase origem,
        DecisoesDeCronogramaDaFase cronograma,
        PublicacoesDaFase publicacoes,
        IReadOnlyList<BancaRequerida> bancasRequeridas,
        IReadOnlyList<string>? assinantes = null)
    {
        ConferenciaDaDeclaracaoDaFase.ExigirDeclaracaoPresente(origem, cronograma, publicacoes, bancasRequeridas);

        FaseCronograma fase = new() { Chave = chave };
        fase.AdotarDeclaracao(origem, cronograma, publicacoes, bancasRequeridas);
        fase.DefinirAssinantes(assinantes);

        return fase;
    }

    /// <summary>
    /// Reidrata uma fase de uma <see cref="VersaoConfiguracao"/> congelada, <b>preservando o
    /// <see cref="EntityBase.Id"/></b>: os documentos exigidos e a referência temporal dos dados apontam
    /// para a fase por esse Id, que a reidratação preserva.
    /// </summary>
    /// <remarks>
    /// Reidratar não é criar: as guardas são a última linha contra erro de programação, e a revalidação
    /// de negócio já rodou em <see cref="Criar"/>.
    /// </remarks>
    public static FaseCronograma Reidratar(
        ChaveLocal chave,
        Guid id,
        OrigemDoTipoDeFase origem,
        DecisoesDeCronogramaDaFase cronograma,
        PublicacoesDaFase publicacoes,
        IReadOnlyList<BancaRequerida> bancasRequeridas,
        IReadOnlyList<string>? assinantes = null)
    {
        ConferenciaDaDeclaracaoDaFase.ExigirDeclaracaoPresente(origem, cronograma, publicacoes, bancasRequeridas);
        ConferenciaDaDeclaracaoDaFase.ExigirIdCongelado(id);
        ConferenciaDaDeclaracaoDaFase.ExigirAncoraCoerente(publicacoes.Produtos, publicacoes.RegraRecurso);
        ConferenciaDaDeclaracaoDaFase.ExigirCandidatosAtendidosCoerentes(bancasRequeridas);

        FaseCronograma fase = new() { Id = id, Chave = chave };
        fase.AdotarDeclaracao(origem, cronograma, publicacoes, bancasRequeridas);
        fase.DefinirAssinantes(assinantes);

        return fase;
    }

    private void AdotarDeclaracao(
        OrigemDoTipoDeFase origem,
        DecisoesDeCronogramaDaFase cronograma,
        PublicacoesDaFase publicacoes,
        IReadOnlyList<BancaRequerida> bancasRequeridas)
    {
        DefinirOrigemDoTipoDeFase(origem);
        DefinirCronograma(cronograma);
        FilhasDoAgregado.Substituir(_tiposDeDecisao, TiposDeDecisaoDeclarados.Canonicos(publicacoes.TiposDeDecisao));
        RegraDeHomologacao = publicacoes.RegraDeHomologacao;
        AdotarFilhas(publicacoes.Produtos, bancasRequeridas, publicacoes.RegraRecurso);
    }

    /// <summary>
    /// A fase como está agora, lida como se acabasse de ser declarada: a hidratação do EF materializa estado
    /// violado sem passar por fábrica, e as recusas da declaração o mostram. As listas da fase que a leitura do documento
    /// deixou sem alguma parte (<paramref name="colecoesComParteRecusada"/>) ficam sem julgar nas regras que as quantificam.
    /// </summary>
    public FaseDeclarada Declaracao(IReadOnlySet<string>? colecoesComParteRecusada = null) => FaseDeclarada.Declarar(
        Id,
        OrigemDoTipoDeFase(),
        DecisoesDeCronograma(),
        new PublicacoesDaFase([.. OrdemDaConfiguracao.ProdutosDaFase(_produtos)], RegraRecurso, [.. _tiposDeDecisao.Select(static tipo => tipo.Codigo())], RegraDeHomologacao),
        [.. BancasRequeridas],
        colecoesComParteRecusada);

    /// <summary>O que da fase entra no resultado preliminar que ela publica (ver <see cref="ValueObjects.EntradaDoPreliminar"/>).</summary>
    public EntradaDoPreliminar EntradaDoPreliminar() => EntradaDoPreliminarDaFase.De(this);

    /// <summary>Refaz a cópia de código, sigla e nome da unidade que a fase já tem, pelo valor vivo do cadastro.</summary>
    internal void RecopiarUnidadeResponsavel(UnidadeResponsavelSnapshot viva)
    {
        ArgumentNullException.ThrowIfNull(viva);

        if (UnidadeResponsavel?.OrigemId == viva.OrigemId)
        {
            DefinirUnidadeResponsavel(viva);
        }
    }

    internal void DefinirAssinantes(IReadOnlyList<string>? codigos) =>
        _codigosDosAssinantes = codigos is { Count: > 0 } ? [.. codigos] : null;

    private void DefinirUnidadeResponsavel(UnidadeResponsavelSnapshot? unidade) =>
        UnidadeResponsavel = unidade is null ? null : new UnidadeResponsavelSnapshot(unidade.OrigemId, unidade.Codigo, unidade.Sigla, unidade.Nome);

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) =>
        ProcessoSeletivoId = processoSeletivoId;

    /// <summary>
    /// Atualiza os dados da MESMA fase (mesmo <see cref="EntityBase.Id"/>) em vez de recriá-la, copiando-os
    /// de <paramref name="origem"/>. Serve à redefinição do cronograma, que reconcilia por
    /// <see cref="TipoFaseOrigemId"/> e na qual <see cref="Ordem"/> pode mudar.
    /// </summary>
    /// <remarks>
    /// Recriar a fase trocaria o <c>Id</c> e o <c>CreatedAt</c> de uma fase que nunca deixou de existir, e
    /// derrubaria as referências por Id (documentos exigidos, referência temporal de dados). Os produtos
    /// seguem o mesmo cuidado, reconciliados pelo par ato e papel (<see cref="ProdutosPublicados"/>), e as bancas pelo id
    /// (<see cref="ReconciliacaoDasBancas"/>).
    /// </remarks>
    internal void AtualizarDe(FaseCronograma origem, IReadOnlyList<ProdutoDaFase> produtos)
    {
        ArgumentNullException.ThrowIfNull(origem);
        ArgumentNullException.ThrowIfNull(produtos);

        DefinirOrigemDoTipoDeFase(origem.OrigemDoTipoDeFase());
        DefinirCronograma(origem.DecisoesDeCronograma());
        FilhasDoAgregado.Substituir(_tiposDeDecisao, origem._tiposDeDecisao);
        RegraDeHomologacao = origem.RegraDeHomologacao;
        DefinirAssinantes(origem.Assinantes?.Codigos);
        ReconciliarProdutos(produtos);
        ReporBancasRequeridasDe(origem);
        ReporRegraDeRecursoDe(origem, produtos);
    }

    /// <summary>
    /// Grava o início e o fim novos da mesma fase, em UTC, sem tocar no resto dela. Quem confere se o período novo é aceito é a
    /// retificação, antes de gravar: o período invertido é julgado pelas regras de prazo, e não aqui.
    /// </summary>
    internal void RetificarPreAnalise(string? chave) => EtapaDePreAnaliseChave = chave;

    internal void RetificarPeriodo(DateTimeOffset? inicio, DateTimeOffset? fim) =>
        DefinirCronograma(DecisoesDeCronograma() with { Inicio = inicio, Fim = fim });

    internal void RetificarOrdem(int ordem) =>
        DefinirCronograma(DecisoesDeCronograma() with { Ordem = ordem });

    private OrigemDoTipoDeFase OrigemDoTipoDeFase() => new(
        TipoFaseOrigemId, Codigo, OrigemData, AgrupaEtapas, PermitePedidoDeReenvio, ColetaInscricao, ColetaSolicitacaoIsencao, OrganizadaEmChamadas)
    { Nome = TipoFaseNome };

    private DecisoesDeCronogramaDaFase DecisoesDeCronograma() =>
        new(Ordem, Inicio, Fim, UnidadeResponsavel) { NoMesmoMomentoDaAnterior = NoMesmoMomentoDaAnterior, ReferenciaTemporalDosDados = ReferenciaTemporalDosDados, EtapaDePreAnaliseChave = EtapaDePreAnaliseChave };

    private void DefinirOrigemDoTipoDeFase(OrigemDoTipoDeFase origem)
    {
        TipoFaseOrigemId = origem.OrigemId;
        Codigo = origem.Codigo;
        TipoFaseNome = origem.Nome.Trim();
        OrigemData = origem.OrigemData;
        AgrupaEtapas = origem.AgrupaEtapas;
        PermitePedidoDeReenvio = origem.PermitePedidoDeReenvio;
        ColetaInscricao = origem.ColetaInscricao;
        ColetaSolicitacaoIsencao = origem.ColetaSolicitacaoIsencao;
        OrganizadaEmChamadas = origem.OrganizadaEmChamadas;
    }

    /// <summary>Define a referência já resolvida para uma fase do cronograma.</summary>
    public void DefinirReferenciaTemporalDosDados(ReferenciaTemporalDados? referencia) => ReferenciaTemporalDosDados = referencia;

    private void DefinirCronograma(DecisoesDeCronogramaDaFase cronograma)
    {
        EtapaDePreAnaliseChave = cronograma.EtapaDePreAnaliseChave;
        Ordem = cronograma.Ordem;
        NoMesmoMomentoDaAnterior = cronograma.NoMesmoMomentoDaAnterior;
        ReferenciaTemporalDosDados = cronograma.ReferenciaTemporalDosDados;
        Inicio = JanelaDeTempo.EmUtc(cronograma.Inicio);
        Fim = JanelaDeTempo.EmUtc(cronograma.Fim);
        DefinirUnidadeResponsavel(cronograma.UnidadeResponsavel);
    }

    private void ReconciliarProdutos(IReadOnlyList<ProdutoDaFase> chegados)
    {
        ProdutosReconciliados<ProdutoDaFase> reconciliados = ProdutosPublicados
            .ReconciliarPreservandoIdentidadeMesmoComTrocaDePapel(_produtos, chegados, static ato => ato);

        AdotarProdutos(reconciliados.Produtos);
    }

    /// <summary>Acrescenta bancas depois das já declaradas em cada tipo.</summary>
    internal void RecopiarONomeDoTipo(IReadOnlyDictionary<Guid, string> fases, IReadOnlyDictionary<Guid, string> bancas)
    {
        if (fases.TryGetValue(TipoFaseOrigemId, out string? nome) && !string.IsNullOrWhiteSpace(nome) && nome.Trim().Length <= TipoFaseNomeMaxLength)
        {
            TipoFaseNome = nome.Trim();
        }
        foreach (BancaRequerida banca in _bancasRequeridas)
        {
            banca.RecopiarONomeDoTipo(bancas);
        }
    }

    internal void IncluirBancas(IReadOnlyList<BancaRequerida> bancas) =>
        AdotarBancasRequeridas([.. BancasRequeridas, .. bancas]);

    /// <summary>Retira as bancas indicadas e renumera as que permanecem em cada tipo.</summary>
    internal void RetirarBancas(IReadOnlyCollection<ChaveLocal> chaves) =>
        AdotarBancasRequeridas(BancasRequeridas.Where(banca => !chaves.Contains(banca.Chave)));

    private void ReporBancasRequeridasDe(FaseCronograma origem) => AdotarBancasRequeridas(origem.BancasRequeridas);

    private void ReporRegraDeRecursoDe(FaseCronograma origem, IReadOnlyList<ProdutoDaFase> produtos)
    {
        RegraRecurso = origem.RegraRecurso;
        if (RegraRecurso is null)
        {
            return;
        }

        RegraRecurso.VincularFase(Id);
        AncoraDoRecursoDaFase.Reancorar(RegraRecurso, produtos, _produtos);
    }

    private void AdotarFilhas(
        IReadOnlyList<ProdutoDaFase> produtos,
        IReadOnlyList<BancaRequerida> bancasRequeridas,
        RegraRecursoFase? regraRecurso)
    {
        AdotarProdutos(produtos);
        AdotarBancasRequeridas(bancasRequeridas);

        if (regraRecurso is not null)
        {
            regraRecurso.VincularFase(Id);
            RegraRecurso = regraRecurso;
        }
    }

    private void AdotarProdutos(IEnumerable<ProdutoDaFase> produtos) =>
        FilhasDoAgregado.Substituir(_produtos, produtos, produto => produto.VincularFase(Id));

    private void AdotarBancasRequeridas(IEnumerable<BancaRequerida> bancasRequeridas) =>
        FilhasDoAgregado.Substituir(_bancasRequeridas, ReconciliacaoDasBancas.Reconciliar(_bancasRequeridas, bancasRequeridas), banca => banca.VincularFase(Id));
}
