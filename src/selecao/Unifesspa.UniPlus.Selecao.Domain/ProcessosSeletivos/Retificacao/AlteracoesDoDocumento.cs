namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que o documento enviado muda em relação à versão base, pelo que se grava: cada diferença diz o bloco, a parte (pela chave
/// que ela tem no documento), o campo e o ponteiro que a aponta no documento enviado. Diferença só em campo de leitura não
/// entra, e as partes se casam pela chave, nunca pela posição.
/// </summary>
/// <param name="Itens">As diferenças, na ordem do documento enviado; o que o documento retirou vem no fim da lista que o continha.</param>
public sealed record AlteracoesDoDocumento(IReadOnlyList<AlteracoesDoDocumento.Alteracao> Itens)
{
    internal const string BlocoDoPreenchimento = "/preenchimentoDasVagas";
    internal const string BlocoDasFases = "/cronograma/fases";
    internal const string BlocoDasEtapas = "/etapas";
    internal const string CampoDasBancasDaFase = "bancasRequeridas";
    internal const string CampoDasBancasDaEtapa = "bancas";
    internal const string BlocoDosDocumentosExigidos = "/documentosExigidos";
    internal const string PonteiroDosFormularios = "/formularios";
    internal const string PonteiroDasExigencias = BlocoDosDocumentosExigidos + "/exigencias";
    internal const string PonteiroDasRegrasDeComprovacao = BlocoDosDocumentosExigidos + "/regrasDeComprovacao";

    /// <summary>Os blocos alterados, na ordem das diferenças do documento.</summary>
    public IReadOnlyList<ParteAlterada> PartesAlteradas() =>
        [.. Itens.Select(static item => ParteDoDocumento(item.Ponteiro)).DistinctBy(static parte => parte.Codigo, StringComparer.Ordinal)];

    private static ParteAlterada ParteDoDocumento(string ponteiro)
    {
        string codigo = DimensaoConformidade.DoBlocoDoDocumento(ponteiro);
        string bloco = codigo == DimensaoConformidade.PreenchimentoDasVagas
            ? BlocoDoPreenchimento
            : "/" + DimensaoConformidade.BlocoDoPonteiro(ponteiro);
        return new ParteAlterada(codigo, DimensaoConformidade.Nome(codigo), bloco);
    }

    /// <summary>Indica se o bloco de exigências mudou.</summary>
    public bool MudamAsExigencias => Itens.Any(static item => item.Bloco == BlocoDosDocumentosExigidos || item.Bloco.StartsWith(BlocoDosDocumentosExigidos + "/", StringComparison.Ordinal));

    /// <summary>Indica se modalidades de uma banca mantida mudaram.</summary>
    public bool MudamAsModalidadesDasBancasMantidas => Itens.Any(static item =>
        MudancaDaBancaMantida.De(item)?.Assunto == AssuntoDaBancaMantida.ModalidadesDaConvocacao);

    /// <summary>Indica se os formulários mudaram.</summary>
    public bool MudamOsFormularios => Itens.Any(static item => item.Bloco == PonteiroDosFormularios);

    /// <summary>Indica se o preenchimento das vagas mudou.</summary>
    public bool MudaOPreenchimento => Itens.Any(DoPreenchimento);

    /// <summary>Indica se a versão da regra de ordem de alocação mudou.</summary>
    public bool MudaAOrdemDeAlocacao => Itens.Any(MudancaDaOrdemDeAlocacaoNaRetificacao.Corresponde);

    internal static bool DoPreenchimento(Alteracao item) =>
        item.Bloco == BlocoDoPreenchimento || item.Bloco.StartsWith(BlocoDoPreenchimento + "/", StringComparison.Ordinal);

    /// <summary>Indica se a manifestação de interesse mudou.</summary>
    public bool MudaAManifestacao => Itens.Any(static item => item.Bloco == "/manifestacaoDeInteresse");

    /// <summary>Indica se foram incluídas fases, etapas, bancas ou formulários.</summary>
    public bool IncluemPartes => Itens.Any(static item => AlteracoesAceitasNaRetificacao.ParteIncluida(item)
        || AlteracoesAceitasNaRetificacao.BancaIncluida(item)) || ChavesDosFormulariosIncluidos().Count > 0;

    /// <summary>Indica se os motivos de decisão mudaram, inclusive por retirada.</summary>
    public bool MudamOsMotivos => Itens.Any(static item => item.Bloco == "/motivosDeDecisao");

    /// <summary>Indica se alguma etapa mudou de fase.</summary>
    public bool MudamAFaseDasEtapas => Itens.Any(AlteracoesAceitasNaRetificacao.FaseDaEtapa);

    /// <summary>Indica se mudou a unidade que cuida das bancas de alguma etapa que o processo já tem.</summary>
    public bool MudaAUnidadeDasBancas => Itens.Any(AlteracoesAceitasNaRetificacao.UnidadeDasBancasDaEtapa);

    /// <summary>Chaves das fases retiradas.</summary>
    public IReadOnlySet<string> ChavesDasFasesRetiradas => ChavesRetiradas(BlocoDasFases);

    /// <summary>Chaves das etapas retiradas.</summary>
    public IReadOnlySet<string> ChavesDasEtapasRetiradas => ChavesRetiradas(BlocoDasEtapas);

    /// <summary>Indica se alguma fase ou etapa foi retirada.</summary>
    public bool HaLugaresRetirados => Itens.Any(static item => AlteracoesAceitasNaRetificacao.ParteRetirada(item));

    private HashSet<string> ChavesRetiradas(string bloco) =>
        Itens.Where(item => AlteracoesAceitasNaRetificacao.ParteRetirada(item) && item.Bloco == bloco)
            .Select(static item => item.Chave!).ToHashSet(StringComparer.Ordinal);

    internal Alteracao? Retirada(string bloco, string chave) =>
        Itens.FirstOrDefault(item => AlteracoesAceitasNaRetificacao.ParteRetirada(item) && item.Bloco == bloco && item.Chave == chave);

    /// <summary>Indica se foram incluídos motivos de decisão.</summary>
    public bool IncluemMotivos => Itens.Any(static item => item.Bloco == "/motivosDeDecisao" && item.Tipo == TipoDaAlteracao.ParteIncluida);

    /// <summary>As chaves das exigências incluídas ou retiradas.</summary>
    public HashSet<string> ChavesDasExigencias(TipoDaAlteracao tipo) =>
        Itens.Where(item => item.Bloco == PonteiroDasExigencias && item.Tipo == tipo && item.Chave is not null)
            .Select(static item => item.Chave!).ToHashSet(StringComparer.Ordinal);

    /// <summary>Os códigos dos formulários incluídos.</summary>
    public HashSet<string> ChavesDosFormulariosIncluidos() =>
        Itens.Where(FormularioIncluido).Select(static item => item.Chave!).ToHashSet(StringComparer.Ordinal);

    private static bool FormularioIncluido(Alteracao item) => item.Bloco == PonteiroDosFormularios && item.Chave is not null
        && item.Campo is null && item.Tipo is TipoDaAlteracao.ParteIncluida or TipoDaAlteracao.ParteIncluidaForaDoFim;

    internal static LugarDaBanca? LugarDaBancaDaAlteracao(Alteracao alteracao) =>
        (alteracao.Bloco, alteracao.Campo?.Split('/')[0]) switch
        {
            (BlocoDasFases, CampoDasBancasDaFase) => LugarDaBanca.Fase,
            (BlocoDasEtapas, CampoDasBancasDaEtapa) => LugarDaBanca.Etapa,
            _ => null,
        };

    internal static bool BancaNaListaDoLugar(Alteracao alteracao, TipoDaAlteracao tipo) =>
        alteracao.Chave is not null && alteracao.Tipo == tipo
        && LugarDaBancaDaAlteracao(alteracao) is not null
        && alteracao.Campo is CampoDasBancasDaFase or CampoDasBancasDaEtapa;

    /// <summary>Nenhuma diferença: o documento enviado grava o mesmo que a versão base.</summary>
    public static AlteracoesDoDocumento Nenhuma { get; } = new([]);

    /// <summary>
    /// Uma diferença. <paramref name="Bloco"/> é o ponteiro do bloco do documento ou da lista de partes com chave que a contém
    /// (<c>/cronograma/fases</c>); <paramref name="Chave"/> é a chave da parte, ou nulo fora de lista com chave;
    /// <paramref name="Campo"/> é o caminho do valor dentro da parte (<c>inicio</c>), ou nulo quando a própria parte foi incluída,
    /// retirada ou reordenada; <paramref name="Ponteiro"/> aponta o lugar no documento enviado, ou a lista, quando a parte foi
    /// retirada.
    /// </summary>
    public sealed record Alteracao(string Bloco, string? Chave, string? Campo, string Ponteiro, TipoDaAlteracao Tipo);
}

/// <summary>O tipo da diferença encontrada no documento.</summary>
public enum TipoDaAlteracao
{
    ParteIncluida,
    ParteIncluidaForaDoFim,
    ParteRetirada,
    OrdemAlterada,
    CampoAlterado,
}
