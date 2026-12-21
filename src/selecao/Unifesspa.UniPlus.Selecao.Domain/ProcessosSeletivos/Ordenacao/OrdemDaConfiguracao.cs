namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As chaves de ordenação das listas da configuração. Os formulários no envelope seguem a ordem declarada
/// da versão; a ordem por código dos formulários vale para a declaração viva. O desempate pelo conteúdo
/// escrito, que só o serializador conhece, continua nele.
/// </summary>
public static class OrdemDaConfiguracao
{
    /// <summary>As fases do cronograma, pela ordem declarada e, no empate, pela identidade.</summary>
    public static IOrderedEnumerable<FaseCronograma> Fases(IEnumerable<FaseCronograma> fases)
    {
        ArgumentNullException.ThrowIfNull(fases);

        return fases.OrderBy(static fase => fase.Ordem).ThenBy(static fase => fase.Id);
    }

    /// <summary>A posição da etapa no documento.</summary>
    public static int ChaveDaEtapa(EtapaProcesso etapa)
    {
        ArgumentNullException.ThrowIfNull(etapa);

        return etapa.Ordem;
    }

    /// <summary>As etapas pela ordem declarada.</summary>
    public static IOrderedEnumerable<EtapaProcesso> Etapas(IEnumerable<EtapaProcesso> etapas)
    {
        ArgumentNullException.ThrowIfNull(etapas);

        return etapas.OrderBy(ChaveDaEtapa);
    }

    /// <summary>Os atos que a fase publica, pelo código do ato e pelo papel.</summary>
    public static IOrderedEnumerable<ProdutoDaFase> ProdutosDaFase(IEnumerable<ProdutoDaFase> produtos)
    {
        ArgumentNullException.ThrowIfNull(produtos);

        return produtos.OrderBy(static produto => ChaveDoAto(produto.AtoCodigo), StringComparer.Ordinal)
            .ThenBy(static produto => ChaveDoPapel(produto.Papel), StringComparer.Ordinal);
    }

    /// <summary>Os atos que a etapa publica, pelo código do ato e pelo papel.</summary>
    public static IOrderedEnumerable<ProdutoDaEtapa> ProdutosDaEtapa(IEnumerable<ProdutoDaEtapa> produtos)
    {
        ArgumentNullException.ThrowIfNull(produtos);

        return produtos.OrderBy(static produto => ChaveDoAto(produto.AtoCodigo), StringComparer.Ordinal)
            .ThenBy(static produto => ChaveDoPapel(produto.Papel), StringComparer.Ordinal);
    }

    /// <summary>
    /// Os recursos da etapa, pelo ato do produto em que o prazo se baseia, pela regra, pelo produto e, por último, pela identidade.
    /// </summary>
    public static IOrderedEnumerable<RecursoDaEtapa> RecursosDaEtapa(IEnumerable<RecursoDaEtapa> recursos, IEnumerable<ProdutoDaEtapa> produtos)
    {
        ArgumentNullException.ThrowIfNull(recursos);
        ArgumentNullException.ThrowIfNull(produtos);

        Dictionary<Guid, string> atoDoProduto = produtos.DistinctBy(static produto => produto.Id)
            .ToDictionary(static produto => produto.Id, static produto => $"{ChaveDoAto(produto.AtoCodigo)}\u001f{ChaveDoPapel(produto.Papel)}");

        return recursos.OrderBy(recurso => atoDoProduto.GetValueOrDefault(recurso.ProdutoAncoraId, string.Empty), StringComparer.Ordinal)
            .ThenBy(static recurso => HashCanonicalComputer.NormalizeNfc(recurso.Regra.Codigo), StringComparer.Ordinal)
            .ThenBy(static recurso => HashCanonicalComputer.NormalizeNfc(recurso.Regra.Versao), StringComparer.Ordinal)
            .ThenBy(static recurso => recurso.ProdutoAncoraId)
            .ThenBy(static recurso => recurso.Id);
    }

    /// <summary>
    /// As bancas que a fase requer, pelo código do tipo e pela posição dentro dele; <paramref name="banca"/> acha a banca em cada
    /// item. O par é único na fase e decide a ordem sozinho: o id da banca não entra, nem como desempate.
    /// </summary>
    public static IOrderedEnumerable<T> BancasDaFase<T>(IEnumerable<T> itens, Func<T, BancaRequerida> banca)
    {
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(banca);

        return itens.OrderBy(item => banca(item).Tipo.Codigo.Codigo(), StringComparer.Ordinal)
            .ThenBy(item => banca(item).PosicaoNoTipo);
    }

    /// <summary>As bancas que a fase requer, pelo código do tipo e pela posição dentro dele.</summary>
    public static IOrderedEnumerable<BancaRequerida> BancasDaFase(IEnumerable<BancaRequerida> bancas) =>
        BancasDaFase(bancas, static banca => banca);

    /// <summary>As bancas da etapa, pelo código do tipo e pela posição dentro dele; o id da banca não entra, nem como desempate.</summary>
    public static IOrderedEnumerable<BancaDaEtapa> BancasDaEtapa(IEnumerable<BancaDaEtapa> bancas)
    {
        ArgumentNullException.ThrowIfNull(bancas);

        return bancas.OrderBy(static banca => banca.Tipo.Codigo.Codigo(), StringComparer.Ordinal)
            .ThenBy(static banca => banca.PosicaoNoTipo);
    }

    /// <summary>Os itens de conferência, pela posição declarada.</summary>
    public static IOrderedEnumerable<ItemDeConferencia> ItensDeConferencia(IEnumerable<ItemDeConferencia> itens)
    {
        ArgumentNullException.ThrowIfNull(itens);

        return itens.OrderBy(static item => item.Posicao);
    }

    /// <summary>As modalidades da convocação, pela posição declarada.</summary>
    public static IOrderedEnumerable<ModalidadeDaConvocacaoCopiada> ModalidadesDaConvocacao(IEnumerable<ModalidadeDaConvocacaoCopiada> modalidades)
    {
        ArgumentNullException.ThrowIfNull(modalidades);

        return modalidades.OrderBy(static modalidade => modalidade.Posicao);
    }

    /// <summary>As condições do item, pela alternativa e posição.</summary>
    public static IOrderedEnumerable<ComparacaoDoItemDeConferencia> CondicoesDoItemDeConferencia(IEnumerable<ComparacaoDoItemDeConferencia> condicoes)
    {
        ArgumentNullException.ThrowIfNull(condicoes);

        return condicoes.OrderBy(static condicao => condicao.Alternativa).ThenBy(static condicao => condicao.Posicao);
    }

    /// <summary>As categorias que a banca julga, pelo código.</summary>
    public static IOrderedEnumerable<CategoriaJulgada> CandidatosAtendidos(IEnumerable<CategoriaJulgada> categorias)
    {
        ArgumentNullException.ThrowIfNull(categorias);

        return categorias.OrderBy(static categoria => categoria.Codigo, StringComparer.Ordinal);
    }

    /// <summary>As condições do gatilho de uma exigência, pela alternativa e pela posição dentro dela.</summary>
    public static IOrderedEnumerable<CondicaoGatilho> CondicoesDoGatilho(IEnumerable<CondicaoGatilho> condicoes)
    {
        ArgumentNullException.ThrowIfNull(condicoes);

        return condicoes.OrderBy(static condicao => condicao.Clausula).ThenBy(static condicao => condicao.Posicao);
    }

    /// <summary>Os formulários do processo, pela ordem ordinal do código.</summary>
    public static IOrderedEnumerable<FormularioProcesso> Formularios(IEnumerable<FormularioProcesso> formularios)
    {
        ArgumentNullException.ThrowIfNull(formularios);

        return formularios.OrderBy(static formulario => formulario.Codigo, CodigoDoFormulario.OrdemOrdinal);
    }

    /// <summary>As páginas de um formulário, pela ordem declarada.</summary>
    public static IOrderedEnumerable<PaginaDoFormulario> Paginas(IEnumerable<PaginaDoFormulario> paginas)
    {
        ArgumentNullException.ThrowIfNull(paginas);

        return paginas.OrderBy(static pagina => pagina.Ordem);
    }

    /// <summary>Os termos exigidos por um formulário, pela ordem declarada.</summary>
    public static IOrderedEnumerable<TermoExigidoFormulario> TermosDoFormulario(IEnumerable<TermoExigidoFormulario> termos)
    {
        ArgumentNullException.ThrowIfNull(termos);

        return termos.OrderBy(static termo => termo.Ordem);
    }

    /// <summary>Os campos coletados, pela ordem do código do formulário que os coleta e pela ordem dentro dele.</summary>
    public static IOrderedEnumerable<DadoColetado> Campos(IEnumerable<DadoColetado> campos, IEnumerable<FormularioProcesso> formularios)
    {
        ArgumentNullException.ThrowIfNull(campos);
        ArgumentNullException.ThrowIfNull(formularios);

        Dictionary<Guid, string> codigos = CodigosPorFormulario(formularios);
        return campos.OrderBy(campo => CodigoDoDono(codigos, campo.FormularioId), StringComparer.Ordinal).ThenBy(static campo => campo.Ordem);
    }

    /// <summary>Os grupos repetíveis, pela ordem do código do formulário que os coleta e pela ordem dentro dele.</summary>
    public static IOrderedEnumerable<GrupoColetado> Grupos(IEnumerable<GrupoColetado> grupos, IEnumerable<FormularioProcesso> formularios)
    {
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(formularios);

        Dictionary<Guid, string> codigos = CodigosPorFormulario(formularios);
        return grupos.OrderBy(grupo => CodigoDoDono(codigos, grupo.FormularioId), StringComparer.Ordinal).ThenBy(static grupo => grupo.Ordem);
    }

    /// <summary>Os campos de um mesmo grupo repetível, pela ordem dentro dele.</summary>
    public static IOrderedEnumerable<DadoColetado> CamposDoGrupo(IEnumerable<DadoColetado> campos)
    {
        ArgumentNullException.ThrowIfNull(campos);

        return campos.OrderBy(static campo => campo.Ordem);
    }

    /// <summary>Os termos exigidos, pelo código do formulário que os exige e pela ordem dentro dele.</summary>
    public static IOrderedEnumerable<TermoExigidoFormulario> TermosExigidos(IEnumerable<TermoExigidoFormulario> termos, IEnumerable<FormularioProcesso> formularios)
    {
        ArgumentNullException.ThrowIfNull(termos);
        ArgumentNullException.ThrowIfNull(formularios);

        Dictionary<Guid, string> codigos = CodigosPorFormulario(formularios);
        return termos.OrderBy(termo => CodigoDoDono(codigos, termo.FormularioId), StringComparer.Ordinal).ThenBy(static termo => termo.Ordem);
    }

    /// <summary>As opções declaradas, pelo código do dado, pela ordem declarada e pelo código da opção.</summary>
    public static IOrderedEnumerable<OpcaoDoDado> OpcoesDeclaradas(IEnumerable<OpcaoDoDado> opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);

        return opcoes.OrderBy(static opcao => opcao.DadoCodigo, StringComparer.Ordinal)
            .ThenBy(static opcao => opcao.Ordem)
            .ThenBy(static opcao => opcao.Codigo, StringComparer.Ordinal);
    }

    /// <summary>As regras de comprovação irmãs, pela ordem declarada; no empate, vale a ordem de entrada.</summary>
    public static IOrderedEnumerable<RegraDeComprovacao> RegrasDeComprovacao(IEnumerable<RegraDeComprovacao> regras)
    {
        ArgumentNullException.ThrowIfNull(regras);

        return regras.OrderBy(static regra => regra.Ordem);
    }

    /// <summary>Os critérios de desempate, pela ordem declarada.</summary>
    public static IOrderedEnumerable<CriterioDesempate> CriteriosDeDesempate(IEnumerable<CriterioDesempate> criterios)
    {
        ArgumentNullException.ThrowIfNull(criterios);

        return criterios.OrderBy(static criterio => criterio.Ordem);
    }

    /// <summary>As regras de cálculo de um dado, pela ordem declarada.</summary>
    public static IOrderedEnumerable<RegraDerivacaoConfigurada> RegrasDoCalculo(IEnumerable<RegraDerivacaoConfigurada> regras)
    {
        ArgumentNullException.ThrowIfNull(regras);

        return regras.OrderBy(static regra => regra.Ordem);
    }

    /// <summary>Os destinos da cascata, pelo código da modalidade de origem e pela ordem dentro dela.</summary>
    public static IOrderedEnumerable<DestinoRemanejamento> DestinosDaCascata(IEnumerable<DestinoRemanejamento> destinos)
    {
        ArgumentNullException.ThrowIfNull(destinos);

        return destinos.OrderBy(static destino => destino.ModalidadeOrigemCodigo, StringComparer.Ordinal).ThenBy(static destino => destino.Ordem);
    }

    private static Dictionary<Guid, string> CodigosPorFormulario(IEnumerable<FormularioProcesso> formularios) =>
        formularios.ToDictionary(static formulario => formulario.Id, static formulario => formulario.Codigo.Valor);

    private static string CodigoDoDono(Dictionary<Guid, string> codigos, Guid? formularioId) =>
        formularioId is { } id ? codigos.GetValueOrDefault(id, string.Empty) : string.Empty;

    private static string ChaveDoAto(string atoCodigo) => HashCanonicalComputer.NormalizeNfc(atoCodigo);

    private static string ChaveDoPapel(PapelDaPublicacaoPrevista? papel) => papel?.ToString() ?? string.Empty;
}
