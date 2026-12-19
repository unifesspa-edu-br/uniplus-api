namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As etapas declaradas de um processo, na ordem em que chegaram. Reúne as regras que dependem de mais de uma etapa, cada
/// uma devolvendo todas as suas causas, e projeta nos itens do checklist as que o painel mostra.
/// </summary>
public sealed record EtapasDoProcesso
{
    private const string ListaDasEtapas = "etapas";
    internal const string CampoDaFase = "faseCodigo";

    public EtapasDoProcesso(IReadOnlyList<EtapaDeclarada> etapas, bool leituraRecusouEtapa = false)
    {
        ArgumentNullException.ThrowIfNull(etapas);

        Etapas = etapas;
        EtapasRecusadasPelaLeitura = leituraRecusouEtapa ? [FaseOuEtapaCitada.ListaDeEtapasRecusada()] : [];
    }

    public IReadOnlyList<EtapaDeclarada> Etapas { get; }

    /// <summary>As etapas com parte recusada no caminho dado.</summary>
    internal IReadOnlyList<FaseOuEtapaCitada> EtapasComParteRecusadaEm(string caminho) =>
        [.. Etapas.Where(etapa => etapa.ParteRecusadaEm(caminho)).Select(static etapa => etapa.Citada)];

    /// <summary>
    /// Se a leitura do documento recusou alguma etapa inteira: a etapa recusada não está em <see cref="Etapas"/>, e a regra que conclui
    /// que nenhuma etapa tem algo não o conclui.
    /// </summary>
    public bool LeituraRecusouEtapa => EtapasRecusadasPelaLeitura.Count > 0;

    /// <summary>As etapas ou a lista de etapas recusadas pela leitura.</summary>
    public IReadOnlyList<FaseOuEtapaCitada> EtapasRecusadasPelaLeitura { get; internal init; } = [];

    /// <summary>Se alguma etapa declarada tem a nota importada do ENEM.</summary>
    public bool UsaNotaDoEnem => Etapas.Any(static etapa => etapa.NotaVemDoEnem);

    /// <summary>Se o uso da nota do ENEM não se sabe: nenhuma etapa declarada o usa, e a leitura recusou etapa que poderia usá-lo.</summary>
    public bool UsoDaNotaDoEnemIndeterminado => LeituraRecusouEtapa && !UsaNotaDoEnem;

    /// <summary>
    /// Se a leitura do documento recusou alguma fase da lista: a fase que a etapa declarou pode ser a recusada, e a etapa sem fase
    /// declarada deixa de ser julgada.
    /// </summary>
    public bool TemParteRecusadaNaListaDeFases => FasesRecusadasPelaLeitura.Count > 0;

    /// <summary>As fases ou a lista de fases recusadas pela leitura.</summary>
    public IReadOnlyList<FaseOuEtapaCitada> FasesRecusadasPelaLeitura { get; internal init; } = [];

    /// <summary>As etapas do processo vivo, cada uma lida como declarou: as recusas do estado carregado do banco ficam à vista.</summary>
    public static EtapasDoProcesso Das(IEnumerable<EtapaProcesso> etapas) => Das(etapas, OrigemNoDocumento.Identidade);

    /// <summary>
    /// As etapas, na ordem oficial, lidas contra a origem do documento: a lista de uma etapa com parte recusada pela leitura
    /// fica sem julgar nas regras que a quantificam.
    /// </summary>
    public static EtapasDoProcesso Das(IEnumerable<EtapaProcesso> etapas, OrigemNoDocumento origem)
    {
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(origem);

        return new(
            [.. etapas.Select((etapa, posicao) => etapa.Declaracao(origem.PartesRecusadasDe($"etapas[{posicao}]")) with
                { PosicaoNoDocumento = origem.TemPosicaoDeOrigem(ListaDasEtapas, posicao) ? origem.PosicaoDeOrigem(ListaDasEtapas, posicao) + 1 : null })])
        {
            FasesRecusadasPelaLeitura = origem.PartesRecusadasPorInteiro(CronogramaDoProcesso.ListaDasFases),
            EtapasRecusadasPelaLeitura = origem.PartesRecusadasPorInteiro(ListaDasEtapas),
        };
    }

    /// <summary>A etapa de nota do ENEM, quando o processo declara uma só; com duas, nenhuma é a designada.</summary>
    public EtapaDeclarada? EtapaDeNotaDoEnem
    {
        get
        {
            EtapaDeclarada[] doEnem = [.. Etapas.Where(static etapa => etapa.NotaVemDoEnem)];

            return doEnem.Length == 1 ? doEnem[0] : null;
        }
    }

    public EtapaDeclarada? Etapa(Guid id) => Etapas.FirstOrDefault(etapa => etapa.Id == id);

    /// <summary>
    /// Uma recusa em <c>id</c> para cada posição, da segunda ocorrência em diante, cujo identificador já apareceu; o que não foi
    /// informado não conta, e a mensagem não repete o identificador.
    /// </summary>
    public static IReadOnlyList<FieldError> RecusasDosIdentificadoresRepetidos(IEnumerable<Guid?> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);

        return [.. PosicoesComIdRepetido(ids).Select(static posicao => NaEtapa(posicao, "id", IdRepetido()))];
    }

    private static IEnumerable<int> PosicoesComIdRepetido(IEnumerable<Guid?> ids)
    {
        HashSet<Guid> vistos = [];
        return ids.Select(static (id, posicao) => (id, posicao))
            .Where(par => EtapaJaIdentificada(par.id) && !vistos.Add(par.id!.Value))
            .Select(static par => par.posicao);
    }

    // Etapa nova vem sem id ou com o identificador vazio, e não participa da conferência de id repetido.
    private static bool EtapaJaIdentificada(Guid? id) => id.HasValue && id.Value != Guid.Empty;

    public static DomainError IdRepetido() => new(
        "ProcessoSeletivo.IdEtapaDuplicado",
        "O mesmo identificador de etapa aparece em mais de uma etapa do processo — cada etapa tem identificador próprio.");

    public IReadOnlyList<FieldError> RecusasDasDeclaracoes() =>
    [
        .. Etapas.SelectMany(static (etapa, posicao) => etapa.Recusas.Select(recusa => NaEtapa(posicao, recusa.Error.Code == "EtapaProcesso.OrdemInvalida" ? null : recusa.Field, recusa.Error))),
    ];

    /// <summary>As recusas das declarações cujo código de erro está entre os pedidos.</summary>
    public IReadOnlyList<FieldError> RecusasDasDeclaracoes(IReadOnlySet<string> codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);

        return [.. RecusasDasDeclaracoes().Where(recusa => codigos.Contains(recusa.Error.Code))];
    }

    public IReadOnlyList<FieldError> Conferir() => ConjuntoDasEtapas.Recusas(Etapas, LeituraRecusouEtapa);

    /// <summary>
    /// O item de que as etapas, em conjunto, não repetem identificador nem ordem e compõem a nota como o processo exige: a
    /// mesma recusa que a conferência da configuração chama.
    /// </summary>
    public ItemConformidade ItemDasEtapasEmConjunto() => Veredicto.Com(Conferir(), EtapasRecusadasPelaLeitura).NoItem(
        "etapas_em_conjunto",
        DimensaoConformidade.Etapas,
        "Etapas: as etapas não repetem identificador nem ordem e compõem a nota final");

    /// <summary>O preliminar de um tipo de ato exige o definitivo do mesmo tipo dentro da própria etapa.</summary>
    public IReadOnlyList<FieldError> ConferirFechamentoDoCiclo(NomesDosTiposDeAto nomes)
    {
        ArgumentNullException.ThrowIfNull(nomes);

        return
        [
            .. Etapas.SelectMany((etapa, posicao) =>
                ProdutosJulgaveis(etapa).Select(tipo => NaEtapa(posicao, "produtos", PreliminarSemDefinitivo(etapa.Nome, nomes.NomeDe(tipo))))),
        ];
    }

    // O ciclo de um preliminar sem definitivo lê a lista dos produtos inteira: com parte recusada, o definitivo pode ser ela.
    private static IReadOnlyList<string> ProdutosJulgaveis(EtapaDeclarada etapa) =>
        etapa.ParteRecusadaEm(EtapaDeclarada.ListaDosProdutos) ? [] : etapa.Atos.TiposComCicloAberto();

    /// <summary>
    /// Toda etapa publicada declara a fase em que acontece; uma causa por etapa sem fase. A etapa cuja fase a leitura recusou, ou que
    /// pode ter citado uma fase que a leitura recusou, não está sem fase: a causa é a da leitura.
    /// </summary>
    public IReadOnlyList<FieldError> ConferirCompletude() =>
    [
        .. Etapas
            .Select(static (etapa, posicao) => (etapa, posicao))
            .Where(par => par.etapa.FaseCodigo is null && !FaseSemJulgar(par.etapa))
            .Select(static par => NaEtapa(par.posicao, CampoDaFase, EtapaSemFaseDeclarada(par.etapa.Nome))),
    ];

    /// <summary>Se a etapa sem fase declarada não se julga: a leitura recusou o campo da fase dela ou alguma fase da lista.</summary>
    internal bool FaseSemJulgar(EtapaDeclarada etapa) =>
        etapa.FaseCodigo is null && (etapa.ParteRecusadaEm(CampoDaFase) || TemParteRecusadaNaListaDeFases);

    public ItemConformidade ItemDaAncoraDoRecurso()
    {
        FaseOuEtapaCitada[] partes = [.. Etapas.Where(AncoraSemJulgar).Select(static parte => parte.Citada), .. EtapasRecusadasPelaLeitura];
        return new ItemConformidade("cronograma_ancora_do_recurso_da_etapa", DimensaoConformidade.Cronograma,
            FaseOuEtapaCitada.ComParteRecusada("Cronograma: o prazo de cada recurso da etapa começa na publicação de um produto preliminar da própria etapa", partes),
            RecusasDasDeclaracoes(JanelasRecursaisDaEtapa.CodigosDaAncora).Count == 0 && partes.Length == 0);
    }

    // Nunca aprovado por omissão: com produto recusado na leitura, a publicação de referência de um recurso pode ser ele; com
    // recurso recusado, a publicação dele não foi conferida.
    private static bool AncoraSemJulgar(EtapaDeclarada etapa) =>
        (etapa.ParteRecusadaEm(EtapaDeclarada.ListaDosProdutos) && etapa.Atos.TemRecursos)
        || etapa.ParteRecusadaEm(EtapaDeclarada.ListaDosRecursos);

    /// <summary>
    /// O item de que as declarações das etapas não têm recusa fora das que já têm item próprio (evento que inicia o prazo do recurso): a conferência da
    /// configuração recusa toda declaração, e o painel mostra o que sobra aqui.
    /// </summary>
    public ItemConformidade ItemDasDeclaracoes() => new(
        "etapas_declaradas",
        DimensaoConformidade.Etapas,
        "Etapas: cada etapa declara período, avaliação, produtos e bancas coerentes",
        RecusasDasDeclaracoes().Count == RecusasDasDeclaracoes(JanelasRecursaisDaEtapa.CodigosDaAncora).Count);

    public IReadOnlyList<ItemConformidade> ItensDaEscala(CitacoesDeNota citacoes) => ConformidadeDaAvaliacaoDasEtapas.ItensDaEscala(Etapas, citacoes, EtapasRecusadasPelaLeitura);

    public IReadOnlyList<ItemConformidade> ItensDaAvaliacao(CitacoesDeNota citacoes) => ConformidadeDaAvaliacaoDasEtapas.ItensDaAvaliacao(Etapas, citacoes, EtapasRecusadasPelaLeitura);

    internal static DomainError PreliminarSemDefinitivo(string nomeDaEtapa, string? nomeDoTipo) => new(
        ProcessoSeletivoErrorCodes.EtapaComPreliminarSemDefinitivo,
        nomeDoTipo is null
            ? $"A etapa '{nomeDaEtapa}' publica um resultado preliminar e não publica o definitivo do mesmo tipo de ato. Publique o resultado definitivo na própria etapa."
            : $"A etapa '{nomeDaEtapa}' publica o resultado preliminar do ato '{nomeDoTipo}' e não publica o definitivo do mesmo tipo. Publique o resultado definitivo na própria etapa.");

    internal static DomainError EtapaSemFaseDeclarada(string nomeDaEtapa) => new(
        "ProcessoSeletivo.EtapaSemFaseDeclarada",
        $"A etapa '{nomeDaEtapa}' não declara a fase em que acontece — declare a fase antes de publicar ou retificar o processo.");

    /// <summary>Localiza a recusa na etapa da posição; sem campo, o lugar é a própria etapa.</summary>
    internal static FieldError NaEtapa(int posicao, string? campo, DomainError erro) =>
        new FieldError(campo, erro).NoCaminhoDoItem($"etapas[{posicao}]");
}
