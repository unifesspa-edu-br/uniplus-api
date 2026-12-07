namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class CitacoesDosFormularios
{
    internal static readonly IReadOnlyDictionary<string, string> SemCatalogo = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// Monta o grafo de dependência conjunto a partir das dimensões da configuração
    /// que o alimentam — os dados coletados (campo + dado + regras do item), as regras de derivação
    /// (dado derivado + dependências), as exigências (gatilho), as seções com exibição condicional e
    /// os termos com condição — e valida a sua
    /// aciclicidade sobre as quatro classes de aresta juntas. Projeção read-only, sem mutar o
    /// agregado: um ciclo volta como erro nomeado, nunca lança. O congelamento do grafo no envelope e
    /// a recusa de publicação por ciclo são da fatia de determinismo (§7).
    /// </summary>
    public static Result<GrafoDependenciaConjunta> ConstruirGrafoDependencia(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return GrafoDependenciaConjunta.Construir([.. configuracao.Coleta.Itens], configuracao.DerivacoesEfetivas(), configuracao.Exigencias.DocumentosExigidos, configuracao.Coleta.Formularios, configuracao.Coleta.TermosExigidos, configuracao.Coleta.GruposColetados);
    }

    internal static string TextoDaCitacaoOrfa(string dado, string regra, string formulario) =>
        $"O dado '{dado}', citado por {regra} do formulário de {formulario}, deixaria de ser conhecido por ele.";

    /// <summary>A quantidade que o teto do formulário conta: cada item, cada grupo e cada campo de grupo.</summary>
    internal static int QuantidadeNoTeto(int itens, IEnumerable<GrupoColetado> grupos) =>
        FormaDoItem.QuantidadeNoTeto(itens, grupos.Select(static g => g.Subitens.Count));

    internal static int QuantidadeNoTeto(int itens, IEnumerable<GrupoDoGrafo> grupos) =>
        FormaDoItem.QuantidadeNoTeto(itens, grupos.Select(static g => g.Subitens.Count));

    /// <summary>Os itens e os grupos, na forma que a estrutura confere: o grupo ocupa uma posição na ordem dos itens.</summary>
    internal static IReadOnlyList<ItemEstrutura> ParaEstrutura(IEnumerable<DadoColetado> itens, IEnumerable<GrupoColetado> grupos) =>
        [.. itens.Select(static f => new ItemEstrutura(f.DadoCodigo, f.Ordem, f.PaginaCodigo)), .. grupos.Select(static g => g.ParaEstrutura())];

    internal static IReadOnlyList<ItemEstrutura> ParaEstrutura(IEnumerable<ItemDoGrafo> itens, IEnumerable<GrupoDoGrafo> grupos) =>
        [.. itens.Select(static i => new ItemEstrutura(i.DadoCodigo, i.Ordem, i.PaginaCodigo)),
         .. grupos.Select(static g => new ItemEstrutura(g.Codigo, g.Ordem, g.PaginaCodigo))];

    /// <summary>
    /// A primeira regra de item ou condição de termo que cita dado que o formulário dela não
    /// conhece, na leitura do edital congelado. O formulário da inscrição cita só os campos dele; os demais citam também os da inscrição.
    /// </summary>
    public static DomainError? CitacaoInvalidaNosFormularios(
        IEnumerable<FaseCronograma> cronograma, IReadOnlyCollection<FormularioProcesso> formularios,
        IReadOnlyCollection<DadoColetado> dados, IReadOnlyCollection<TermoExigidoFormulario> termos,
        IReadOnlyCollection<ConfiguracaoDerivacaoDado> derivacoes, IReadOnlyCollection<GrupoColetado>? grupos,
        CatalogoDosDadosCitados catalogo)
    {
        ArgumentosObrigatoriosParaConferirCitacoes(cronograma, formularios, dados, termos, derivacoes, catalogo);
        HashSet<CodigoDoFormulario> codigosDaInscricao = [.. FormulariosDaInscricao.De([.. formularios.Select(static f => f.Declarado)], cronograma).Select(static f => f.Codigo)];
        IReadOnlySet<Guid> daInscricao = formularios.Where(f => codigosDaInscricao.Contains(f.Codigo)).Select(static f => f.Id).ToHashSet();
        Dictionary<string, IReadOnlyCollection<string>> dependenciasDasDerivacoes = ConhecimentoDosDados.MapaDeDerivacoes(derivacoes, catalogo.DependenciasDosDerivados);
        IReadOnlyCollection<string> calculados = [.. catalogo.CalculadosSemRespostaNemRegraDoProcesso(dependenciasDasDerivacoes)];
        return formularios.Select(formulario => CitacaoInvalidaDoFormulario(
            formulario, dados, termos, grupos ?? [], daInscricao, dependenciasDasDerivacoes, calculados))
            .FirstOrDefault(static recusa => recusa is not null);
    }

    private static void ArgumentosObrigatoriosParaConferirCitacoes(
        IEnumerable<FaseCronograma> cronograma, IReadOnlyCollection<FormularioProcesso> formularios,
        IReadOnlyCollection<DadoColetado> dados, IReadOnlyCollection<TermoExigidoFormulario> termos,
        IReadOnlyCollection<ConfiguracaoDerivacaoDado> derivacoes, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(formularios);
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(termos);
        ArgumentNullException.ThrowIfNull(derivacoes);
        ArgumentNullException.ThrowIfNull(catalogo);
    }

    private static DomainError? CitacaoInvalidaDoFormulario(
        FormularioProcesso formulario, IReadOnlyCollection<DadoColetado> dados, IReadOnlyCollection<TermoExigidoFormulario> termos,
        IReadOnlyCollection<GrupoColetado> grupos, IReadOnlySet<Guid> daInscricao,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes, IReadOnlyCollection<string> calculados)
    {
        DadoColetado[] itens = [.. dados.Where(f => f.FormularioId == formulario.Id)];
        HashSet<string> citaveisDaInscricao = DadosConhecidosNoFormulario(formulario, dados, daInscricao, calculados);
        return CitacaoInvalida(
            formulario.Paginas,
            itens,
            termos.Where(t => t.FormularioId == formulario.Id),
            grupos.Where(g => g.FormularioId == formulario.Id),
            DependenciasDe(itens, citaveisDaInscricao, derivacoes, grupos.Where(g => g.FormularioId == formulario.Id)));
    }

    private static HashSet<string> DadosConhecidosNoFormulario(
        FormularioProcesso formulario, IReadOnlyCollection<DadoColetado> dados,
        IReadOnlySet<Guid> daInscricao, IReadOnlyCollection<string> calculados)
    {
        HashSet<string> conhecidos = daInscricao.Contains(formulario.Id)
            ? new(StringComparer.Ordinal)
            : PartesDoFormulario.DadosDosFormularios(dados.Where(static f => f.GrupoColetadoId is null), daInscricao);
        conhecidos.UnionWith(calculados);
        return conhecidos;
    }

    /// <summary>A primeira regra de item, de seção, de grupo ou de termo que cita dado que as dependências dadas não alcançam.</summary>
    internal static DomainError? CitacaoInvalida(
        IReadOnlyCollection<PaginaDoFormulario> paginas,
        IEnumerable<DadoColetado> itens,
        IEnumerable<TermoExigidoFormulario> termos,
        IEnumerable<GrupoColetado> grupos,
        DependenciasDoFormulario dependencias) =>
        GrafoDoFormulario.CitacaoInvalida(
            [.. itens.Select(static i => i.ParaGrafo())], [.. paginas.Select(static e => e.ParaGrafo())],
            termos.Select(static t => t.ParaGrafo()), dependencias,
            [.. grupos.Select(static g => g.ParaGrafo())]);

    /// <summary>
    /// O que as regras do formulário podem citar: os campos dele, na ordem; os dos formulários da
    /// inscrição, quando ele não é um deles; e os derivados por regra desses.
    /// </summary>
    internal static DependenciasDoFormulario DependenciasDe(
        IEnumerable<DadoColetado> itens,
        IReadOnlySet<string> daInscricao,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes, IEnumerable<GrupoColetado>? grupos = null) =>
        GrafoDoFormulario.Dependencias(itens.Select(static f => f.ParaGrafo()), daInscricao, derivacoes, grupos?.Select(static g => g.ParaGrafo()));

    internal static HashSet<string> CitaveisComOsDadosCalculados(
        ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado, CatalogoDosDadosCitados catalogo,
        Dictionary<string, IReadOnlyCollection<string>> derivacoes)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        return ComOsCalculadosCitaveis(DadosDaInscricaoCitaveisPor(configuracao, declarado), catalogo, derivacoes);
    }

    private static HashSet<string> ComOsCalculadosCitaveis(
        IEnumerable<string> daInscricao, CatalogoDosDadosCitados catalogo, IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes) =>
        new(daInscricao.Concat(catalogo.CalculadosSemRespostaNemRegraDoProcesso(derivacoes)), StringComparer.Ordinal);

    private static HashSet<string> DadosDaInscricaoCitaveisPor(ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado) =>
        configuracao.EhDaInscricao(declarado) ? new HashSet<string>(StringComparer.Ordinal) : configuracao.DadosDaInscricao();

    internal static Dictionary<string, IReadOnlyCollection<string>> DependenciasDasDerivacoes(ConfiguracaoDeclarada configuracao, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        return ConhecimentoDosDados.MapaDeDerivacoes(configuracao.DerivacoesEfetivas(), catalogo.DependenciasDosDerivados);
    }
}
