namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Enums;

using ProcessosSeletivos.Bancas;
using ProcessosSeletivos.Etapas;

using Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Etapa <em>pontuada</em> do <see cref="ProcessoSeletivo"/> (peso, caráter, nota mínima e escala do
/// lançamento), distinta da fase do cronograma, que é o eixo temporal do certame. Entidade interna do
/// agregado: criada, substituída e persistida exclusivamente pela raiz.
/// </summary>
/// <remarks>
/// Sem soft delete: a configuração em rascunho é substituível por inteiro, e a trilha do que valeu em
/// cada publicação é o snapshot de congelamento (UNI-REQ-0019).
/// </remarks>
public sealed class EtapaProcesso : EntityBase, IParteDoProcesso
{
    /// <summary>Alinhado a <c>EtapaProcessoConfiguration</c> (varchar(300)).</summary>
    public const int NomeMaxLength = 300;

    public ChaveLocal Chave { get; private set; }

    public Guid ProcessoSeletivoId { get; private set; }

    /// <summary>
    /// Código canônico da fase onde a etapa acontece (ex.: <c>"AVALIACAO"</c>); é por código, e não por
    /// id, porque o id da fase não identifica a fase fora do processo.
    /// </summary>
    public string? FaseCodigo { get; private set; }

    /// <summary>Chave local da fase que produz os dados que a etapa de conferência confere; exclusiva com <see cref="EtapaProdutoraChave"/>.</summary>
    public string? FaseProdutoraChave { get; private set; }

    /// <summary>Chave local da etapa que produz os dados que a etapa de conferência confere; exclusiva com <see cref="FaseProdutoraChave"/>.</summary>
    public string? EtapaProdutoraChave { get; private set; }

    /// <summary>Chave local da etapa de conferência que antecede esta etapa de análise documental.</summary>
    public string? EtapaDePreAnaliseChave { get; private set; }

    /// <summary>As chaves da pré-análise como a etapa as guarda.</summary>
    public VinculosDaPreAnalise Vinculos => new(FaseProdutoraChave, EtapaProdutoraChave, EtapaDePreAnaliseChave);

    public string Nome { get; private set; } = string.Empty;
    public CaraterEtapa Carater { get; private set; }

    /// <summary>Cópia por valor do tipo de etapa resolvido em Configuração (ADR-0061), a identidade que a conformidade avalia.</summary>
    public TipoEtapaSnapshot TipoEtapa { get; private set; } = null!;

    public Guid TipoEtapaOrigemId => TipoEtapa.OrigemId;
    public decimal? Peso { get; private set; }
    public decimal? NotaMinima { get; private set; }

    /// <summary>Teto da escala do lançamento; ausente na etapa sem nota e na de nota do ENEM (escala do INEP).</summary>
    public decimal? NotaMaxima { get; private set; }

    /// <summary>De quanto em quanto a nota pode ser lançada; vale só para a nota digitada.</summary>
    public decimal? PassoDoLancamento { get; private set; }

    /// <summary>
    /// Como a nota da etapa é obtida, declarada pela etapa e não pelo tipo. Ausente em rascunho, na
    /// etapa sem nota e na de nota do ENEM.
    /// </summary>
    public FormaDeAvaliacao? FormaDeAvaliacao { get; private set; }

    /// <summary>
    /// Como as notas dos avaliadores viram a nota da etapa (só na forma humana): referência ao catálogo
    /// (código, versão e hash), congelada no snapshot como as regras da classificação.
    /// </summary>
    public ReferenciaRegra? RegraConsolidacao { get; private set; }

    /// <summary>
    /// Os níveis entre os quais a banca escolhe em cada item, em ordem de apresentação; ausente
    /// quando a etapa lança nota digitada.
    /// </summary>
    public IReadOnlyList<NivelDeAtendimento>? EscalaDeAtendimento => _escalaDeAtendimento.Count == 0 ? null : [.. _escalaDeAtendimento.OrderBy(static nivel => nivel.Ordem)];

    private readonly List<NivelDeAtendimento> _escalaDeAtendimento = [];

    public PredicadoDnf? CondicaoDoPublico { get; private set; }

    /// <summary>Cópia por valor da unidade que cuida das bancas da etapa; ausente quando a etapa não a declara.</summary>
    public UnidadeResponsavelSnapshot? UnidadeDasBancas { get; private set; }

    public int Ordem { get; private set; }

    /// <summary>Como a etapa resolve a divisão de votos; ausente quando não declara (comportamento anterior).</summary>
    public RegraDeDivisaoDeVotos? RegraDeDivisaoDeVotos { get; private set; }

    /// <summary>Início do período próprio da etapa, em UTC; ausente quando ela herda a da fase.</summary>
    public DateTimeOffset? Inicio { get; private set; }

    /// <summary>Fim do período próprio, em UTC.</summary>
    public DateTimeOffset? Fim { get; private set; }

    private readonly List<ProdutoDaEtapa> _produtos = [];
    private readonly List<BancaDaEtapa> _bancas = [];
    private readonly List<RecursoDaEtapa> _recursos = [];
    private readonly List<ItemDeAvaliacao> _itensDeAvaliacao = [];
    private readonly List<TipoMotivoDeDecisao> _tiposDeDecisao = [];

    /// <summary>Os tipos de decisão que a etapa declara produzir, em ordem alfabética ordinal e sem repetição.</summary>
    public IReadOnlyList<TipoMotivoDeDecisao> TiposDeDecisao => _tiposDeDecisao.AsReadOnly();

    /// <summary>Os itens em que a nota da etapa se divide, em ordem de apresentação.</summary>
    public IReadOnlyList<ItemDeAvaliacao> ItensDeAvaliacao => [.. _itensDeAvaliacao.OrderBy(static item => item.Ordem)];

    /// <summary>As bancas que a etapa requer (0..*), em ordem canônica: a posição de cada uma é a que as recusas apontam em <c>bancas[p]</c>.</summary>
    public IReadOnlyCollection<BancaDaEtapa> Bancas => [.. OrdemDaConfiguracao.BancasDaEtapa(_bancas)];

    /// <summary>Os prazos de recurso que a etapa abre (0..*), em ordem canônica: a do documento e a do registro publicado.</summary>
    public IReadOnlyCollection<RecursoDaEtapa> Recursos => [.. OrdemDaConfiguracao.RecursosDaEtapa(_recursos, _produtos)];

    /// <summary>Tudo o que a etapa publica, com o papel de cada publicação (0..*).</summary>
    public IReadOnlyCollection<ProdutoDaEtapa> Produtos => _produtos.AsReadOnly();

    /// <summary>A etapa produz resultado quando declara ao menos um produto com papel.</summary>
    public bool ProduzResultado => _produtos.Exists(static p => p.Papel is not null);

    /// <summary>
    /// A etapa compõe a nota final quando o caráter pontua e ela declara peso: é o critério que a inclui
    /// no divisor da média (<see cref="ProcessoSeletivo.CalcularDivisorMedia"/>).
    /// </summary>
    public bool ComponeNota => CaraterDaEtapa.Pontua(Carater) && Peso.HasValue;

    /// <summary>A etapa declara que a nota vem do ENEM, atributo do tipo congelado que o motor de classificação consome.</summary>
    public bool DeclaraNotaDoEnem => TipoEtapa.NotaDeOrigemNoEnem;

    private EtapaProcesso() { }

    /// <summary>
    /// Cria a etapa acumulando toda violação independente (ADR-0125), com as mesmas recusas e a mesma
    /// ordem de <see cref="AtualizarDados"/>. A identidade é do sistema e os itens entram todos como novos.
    /// </summary>
    public static Result<EtapaProcesso> Criar(
        ChaveLocal chave,
        IdentificacaoDaEtapa identificacao,
        DeclaracaoDaAvaliacaoDaEtapa avaliacao,
        IReadOnlyList<ItemDeAvaliacaoDeclarado>? itens = null)
    {
        EtapaProcesso etapa = new() { Chave = chave };
        Result declarada = etapa.AtualizarDados(identificacao, avaliacao, itens);

        return declarada.IsSuccess
            ? Result<EtapaProcesso>.Success(etapa)
            : Result<EtapaProcesso>.ValidationFailure(declarada.Errors);
    }

    /// <summary>
    /// Adota a declaração de um documento lido como a etapa está declarada, <b>sem conferi-la</b>: a recusa da declaração é do
    /// congelamento, que a lê pela <see cref="Declaracao(IReadOnlySet{string}?)"/>. A etapa nasce com identidade nova, e a chave
    /// que o documento declarou para cada item e nível se conserva (<paramref name="itens"/> já a trazem); o conceito da avaliação,
    /// que não é parte da entidade, fica de fora.
    /// </summary>
    internal static EtapaProcesso Adotar(
        ChaveLocal chave,
        IdentificacaoDaEtapa identificacao,
        DeclaracaoDaAvaliacaoDaEtapa avaliacao,
        IReadOnlyList<ItemDeAvaliacao> itens,
        JanelaDeTempo periodo,
        PublicacoesDaEtapa publicacoes,
        IReadOnlyList<BancaDaEtapa> bancas)
    {
        ArgumentNullException.ThrowIfNull(identificacao);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(publicacoes);
        ArgumentNullException.ThrowIfNull(bancas);

        EtapaProcesso etapa = new() { Chave = chave };
        etapa.AdotarAvaliacao(identificacao, avaliacao, itens);
        etapa.AdotarPublicacoes(periodo, publicacoes, bancas);

        return etapa;
    }

    /// <summary>
    /// Reidrata uma etapa de uma <see cref="VersaoConfiguracao"/> congelada, <b>preservando o
    /// <see cref="EntityBase.Id"/></b>, que <see cref="Criar"/> não aceita.
    /// </summary>
    /// <remarks>
    /// O id da etapa, o de cada item de avaliação (<paramref name="itens"/>) e o de cada banca são
    /// congelados no envelope porque o desempate, a eliminação, o lançamento, o recurso e o julgamento apontam para eles; os
    /// ids das demais filhas são regenerados. Os dados vêm de um documento já validado, e o decoder recusa
    /// bytes inválidos com <c>Result</c>: as guardas aqui são só contra erro de programação.
    /// </remarks>
    public static EtapaProcesso Reidratar(
        ChaveLocal chave,
        Guid id,
        IdentificacaoDaEtapa identificacao,
        DeclaracaoDaAvaliacaoDaEtapa avaliacao,
        IReadOnlyList<ItemDeAvaliacao>? itens)
    {
        ArgumentNullException.ThrowIfNull(identificacao);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ConferenciaDaDeclaracaoDaEtapa.ExigirIdentidadeCongelada(id, identificacao.Nome, identificacao.Carater, identificacao.TipoEtapa);

        EtapaProcesso etapa = new() { Id = id, Chave = chave };
        etapa.DefinirIdentificacaoECarater(identificacao);
        etapa.ConservarLancamentoDaNota(avaliacao);
        etapa.SubstituirItens(ReconciliacaoDosItensDeAvaliacao.ReporCongelados(etapa._itensDeAvaliacao, itens ?? []));

        return etapa;
    }

    /// <summary>
    /// Atualiza os dados da MESMA etapa (mesmo <see cref="EntityBase.Id"/>) em vez de recriá-la, para
    /// que o desempate e a eliminação continuem apontando para ela. Recusa sem mutar nada quando a
    /// declaração viola alguma regra.
    /// </summary>
    public Result AtualizarDados(
        IdentificacaoDaEtapa identificacao,
        DeclaracaoDaAvaliacaoDaEtapa avaliacao,
        IReadOnlyList<ItemDeAvaliacaoDeclarado>? itens = null)
    {
        ArgumentNullException.ThrowIfNull(identificacao);
        ArgumentNullException.ThrowIfNull(avaliacao);
        List<FieldError> erros = RecusasDaAtualizacao(identificacao, avaliacao, itens);
        if (erros.Count > 0)
        {
            return Result.ValidationFailure(erros);
        }

        DefinirIdentificacaoECarater(identificacao);
        DefinirLancamentoDaNota(avaliacao);
        SubstituirItens(ReconciliacaoDosItensDeAvaliacao.Reconciliar(_itensDeAvaliacao, itens));

        return Result.Success();
    }

    private List<FieldError> RecusasDaAtualizacao(
        IdentificacaoDaEtapa identificacao, DeclaracaoDaAvaliacaoDaEtapa avaliacao, IReadOnlyList<ItemDeAvaliacaoDeclarado>? itens)
    {
        List<FieldError> erros = ConferenciaDaDeclaracaoDaEtapa.Violacoes(identificacao, avaliacao, itens);
        if (CaraterDaEtapa.RecusaDasDatas(identificacao.Carater, new JanelaDeTempo(Inicio, Fim)) is { } recusa)
        {
            erros.Add(recusa);
        }

        return erros;
    }

    private void DefinirIdentificacaoECarater(IdentificacaoDaEtapa identificacao)
    {
        IdentificacaoDaEtapa normalizada = identificacao.Normalizada();
        Nome = normalizada.Nome;
        Carater = normalizada.Carater;
        TipoEtapa = normalizada.TipoEtapa;
        Ordem = normalizada.Ordem ?? throw new ArgumentException("A ordem da etapa é obrigatória.", nameof(identificacao));
        FaseCodigo = normalizada.FaseCodigo;
        (FaseProdutoraChave, EtapaProdutoraChave, EtapaDePreAnaliseChave) = normalizada.Vinculos;
    }

    private void DefinirLancamentoDaNota(DeclaracaoDaAvaliacaoDaEtapa avaliacao)
    {
        CopiarLancamentoDaNota(avaliacao);
        FilhasDoAgregado.Substituir(_escalaDeAtendimento, ReconciliacaoDosNiveisDeAtendimento.Reconciliar(_escalaDeAtendimento, avaliacao.EscalaDeAtendimento));
    }

    private void ConservarLancamentoDaNota(DeclaracaoDaAvaliacaoDaEtapa avaliacao)
    {
        CopiarLancamentoDaNota(avaliacao);
        FilhasDoAgregado.Substituir(_escalaDeAtendimento, ReconciliacaoDosNiveisDeAtendimento.Conservar(avaliacao.EscalaDeAtendimento));
    }

    private void CopiarLancamentoDaNota(DeclaracaoDaAvaliacaoDaEtapa avaliacao)
    {
        Peso = avaliacao.Peso;
        NotaMinima = avaliacao.NotaMinima;
        NotaMaxima = avaliacao.NotaMaxima;
        PassoDoLancamento = avaliacao.PassoDoLancamento;
        FormaDeAvaliacao = avaliacao.FormaDeAvaliacao;
        RegraConsolidacao = avaliacao.RegraConsolidacao;
    }

    private void AdotarAvaliacao(IdentificacaoDaEtapa identificacao, DeclaracaoDaAvaliacaoDaEtapa avaliacao, IReadOnlyList<ItemDeAvaliacao> itens)
    {
        DefinirIdentificacaoECarater(identificacao);
        ConservarLancamentoDaNota(avaliacao);
        SubstituirItens(itens);
    }

    private void AdotarPublicacoes(JanelaDeTempo periodo, PublicacoesDaEtapa publicacoes, IReadOnlyList<BancaDaEtapa> bancas)
    {
        AplicarPeriodo(periodo.Inicio, periodo.Fim);
        FilhasDoAgregado.Substituir(_tiposDeDecisao, TiposDeDecisaoDeclarados.Canonicos(publicacoes.TiposDeDecisao));
        RegraDeDivisaoDeVotos = publicacoes.RegraDeDivisaoDeVotos;
        SubstituirProdutos(publicacoes.Produtos);
        SubstituirBancas(bancas);
        SubstituirRecursos(publicacoes.Recursos);
    }

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) =>
        ProcessoSeletivoId = processoSeletivoId;

    /// <summary>Substitui a condição que define o público da etapa.</summary>
    public void DefinirCondicaoDoPublico(PredicadoDnf? condicao)
    {
        if (CondicaoDoPublico is null || condicao is null || !CondicaoDoPublico.MesmoConteudo(condicao))
        {
            CondicaoDoPublico = condicao;
        }
    }

    /// <summary>Declara a unidade que cuida das bancas da etapa; nula, retira a declaração. A etapa guarda uma cópia só dela.</summary>
    public void DefinirUnidadeDasBancas(UnidadeResponsavelSnapshot? unidade)
    {
        if (UnidadeDasBancas != unidade)
        {
            UnidadeDasBancas = unidade?.NovaCopia();
        }
    }

    /// <summary>Refaz a cópia de código, sigla e nome da unidade que a etapa já tem, pelo valor vivo do cadastro.</summary>
    internal void RecopiarUnidadeDasBancas(UnidadeResponsavelSnapshot viva)
    {
        ArgumentNullException.ThrowIfNull(viva);

        if (UnidadeDasBancas?.OrigemId == viva.OrigemId)
        {
            DefinirUnidadeDasBancas(viva);
        }
    }

    /// <summary>Declara o período próprio da etapa, normalizado para UTC.</summary>
    public Result DefinirPeriodo(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        JanelaDeTempo periodo = new(inicio, fim);
        if (CaraterDaEtapa.RecusaDasDatas(Carater, periodo) is { } recusa)
        {
            return Result.ValidationFailure([recusa]);
        }

        if (ConferenciaDaDeclaracaoDaEtapa.JanelaInvertida(periodo) is { } invertida)
        {
            return Result.Failure(invertida);
        }

        AplicarPeriodo(inicio, fim);

        return Result.Success();
    }

    /// <summary>Declara por inteiro os tipos de decisão da etapa, acumulando toda recusa; recusada, a etapa fica como estava.</summary>
    public Result DefinirTiposDeDecisao(IReadOnlyList<string?>? bruto)
    {
        IReadOnlyList<FieldError> erros = TiposDeDecisaoDeclarados.Validar(bruto, TiposDeDecisaoDeclarados.Campo);
        if (erros.Count > 0)
        {
            return Result.ValidationFailure(erros);
        }

        FilhasDoAgregado.Substituir(_tiposDeDecisao, TiposDeDecisaoDeclarados.Canonicos(bruto));

        return Result.Success();
    }

    /// <summary>Declara a regra de divisão de votos pelo código escrito; recusado o código, a etapa fica como estava.</summary>
    public Result DefinirRegraDeDivisaoDeVotos(string? codigo)
    {
        Result<RegraDeDivisaoDeVotos?> regra = RegraDeDivisaoDeVotosDaEtapa.Ler(codigo, Nome);
        if (regra.IsSuccess)
        {
            RegraDeDivisaoDeVotos = regra.Value;
        }

        return regra.IsSuccess ? Result.Success() : Result.ValidationFailure(regra.Errors);
    }

    /// <summary>Adota a regra de divisão de votos já conferida, de um documento lido ou de um envelope congelado.</summary>
    public void AdotarRegraDeDivisaoDeVotos(RegraDeDivisaoDeVotos? regra) => RegraDeDivisaoDeVotos = regra;

    /// <summary>
    /// Grava o início e o fim novos da mesma etapa, em UTC. Quem confere se o período novo é
    /// aceito é a retificação, antes de gravar.
    /// </summary>
    internal void RetificarPeriodo(DateTimeOffset? inicio, DateTimeOffset? fim) =>
        AplicarPeriodo(inicio, fim);

    internal void LigarAFase(string faseCodigo) => FaseCodigo = faseCodigo;

    private void AplicarPeriodo(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        Inicio = JanelaDeTempo.EmUtc(inicio);
        Fim = JanelaDeTempo.EmUtc(fim);
    }

    /// <summary>
    /// Substitui os produtos da etapa por inteiro, recusando cada repetição do par ato e papel: dois
    /// registros idênticos tornariam ambíguo o que o recurso ancora. A chave é o par, e não o ato, porque
    /// a mesma matéria é publicada como preliminar e como definitiva (a fase usa a mesma chave).
    /// </summary>
    /// <remarks>
    /// O ato é comparado em NFC, como o documento canônico o emite. A reconciliação pelo par
    /// (<see cref="ProdutosPublicados"/>) preserva a linha do que não mudou: recriá-la giraria o Id, que
    /// entra nos bytes canônicos, e o hash da publicação mudaria a cada gravação idêntica.
    /// </remarks>
    public Result DefinirProdutos(IReadOnlyList<ProdutoDaEtapa> produtos)
    {
        ArgumentNullException.ThrowIfNull(produtos);

        if (ConferenciaDaDeclaracaoDaEtapa.AtosRepetidos(produtos) is [_, ..] repetidos)
        {
            return Result.ValidationFailure(repetidos);
        }

        SubstituirProdutos(ProdutosPublicados
            .ReconciliarPreservandoIdentidade(_produtos, produtos, HashCanonicalComputer.NormalizeNfc).Produtos);

        return Result.Success();
    }

    /// <summary>
    /// Substitui as bancas da etapa por inteiro. A banca declarada com o id de uma banca da etapa a substitui e a mantém; a
    /// que chega sem id, ou com id que não é de banca da etapa, é banca nova. Cada banca recebe a posição no tipo que a ordem
    /// de chegada lhe dá.
    /// </summary>
    public void DefinirBancas(IReadOnlyList<BancaDaEtapa> bancas)
    {
        ArgumentNullException.ThrowIfNull(bancas);

        SubstituirBancas(bancas);
    }

    /// <summary>Acrescenta bancas depois das já declaradas em cada tipo.</summary>
    internal void IncluirBancas(IReadOnlyList<BancaDaEtapa> bancas) =>
        DefinirBancas([.. Bancas, .. bancas]);

    /// <summary>Retira as bancas indicadas e renumera as que permanecem em cada tipo.</summary>
    internal void RetirarBancas(IReadOnlyCollection<ChaveLocal> chaves) =>
        SubstituirBancas(Bancas.Where(banca => !chaves.Contains(banca.Chave)));

    /// <summary>
    /// A etapa como está agora, lida como se acabasse de ser declarada (<see cref="EtapaComoDeclarada"/>). As listas da etapa que a
    /// leitura do documento deixou sem alguma parte (<paramref name="colecoesComParteRecusada"/>) ficam sem julgar nas regras que as
    /// quantificam.
    /// </summary>
    public EtapaDeclarada Declaracao(IReadOnlySet<string>? colecoesComParteRecusada = null) =>
        EtapaComoDeclarada.De(this, colecoesComParteRecusada);

    /// <summary>O que da etapa entra no resultado preliminar que ela publica (ver <see cref="ValueObjects.EntradaDoPreliminar"/>).</summary>
    public EntradaDoPreliminar EntradaDoPreliminar() => EntradaDoPreliminarDaEtapa.De(this);

    /// <summary>Os tipos de ato cujo preliminar a etapa publica sem o definitivo do mesmo tipo.</summary>
    internal IEnumerable<string> TiposComCicloAberto() =>
        CicloRecursal.TiposComCicloAberto(_produtos.Select(static p => (p.AtoCodigo, p.Papel)));

    /// <summary>
    /// As recusas das publicações de referência dos recursos, dadas na posição de cada um (<see cref="Guid.Empty"/> quando
    /// não foi encontrada): o que só a etapa enxerga, que cada recurso aponta um resultado preliminar desta etapa e que não
    /// há dois prazos para o mesmo resultado preliminar. Quem declara os recursos as pede antes de criá-los, para que a
    /// recusa de um recurso não esconda a de outro.
    /// </summary>
    public IReadOnlyList<FieldError> RecusasDasPublicacoesDeReferencia(IReadOnlyList<Guid> publicacoes)
    {
        ArgumentNullException.ThrowIfNull(publicacoes);
        return JanelasRecursaisDaEtapa.Recusas(_produtos, DeclaraNotaDoEnem, publicacoes);
    }

    /// <summary>Substitui os prazos de recurso por inteiro, conferindo as publicações de referência.</summary>
    public Result DefinirRecursos(IReadOnlyList<RecursoDaEtapa> recursos)
    {
        ArgumentNullException.ThrowIfNull(recursos);

        IReadOnlyList<FieldError> recusas = RecusasDasPublicacoesDeReferencia([.. recursos.Select(static recurso => recurso.ProdutoAncoraId)]);
        if (recusas.Count > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        SubstituirRecursos(recursos);

        return Result.Success();
    }

    private void SubstituirProdutos(IEnumerable<ProdutoDaEtapa> produtos) =>
        FilhasDoAgregado.Substituir(_produtos, produtos, produto => produto.VincularEtapa(Id));

    private void SubstituirBancas(IEnumerable<BancaDaEtapa> declaradas) =>
        FilhasDoAgregado.Substituir(_bancas, ReconciliacaoDasBancas.Reconciliar(_bancas, declaradas), banca => banca.VincularEtapa(Id));

    private void SubstituirRecursos(IEnumerable<RecursoDaEtapa> recursos) =>
        FilhasDoAgregado.Substituir(_recursos, recursos, recurso => recurso.VincularEtapa(Id));

    private void SubstituirItens(IEnumerable<ItemDeAvaliacao> itens)
    {
        List<ItemDeAvaliacao> ordenados = [.. itens];
        for (int posicao = 0; posicao < ordenados.Count; posicao++)
        {
            ordenados[posicao].DefinirOrdem(posicao + 1);
        }

        FilhasDoAgregado.Substituir(_itensDeAvaliacao, ordenados, item => item.VincularEtapa(Id));
    }
}
