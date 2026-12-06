namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A visão da coleta de um formulário do processo (UNI-REQ-0144, UNI-REQ-0145, UNI-REQ-0146): o formulário
/// declarado, os campos com o dado que cada um produz, os grupos repetíveis com os campos deles, as seções
/// e os termos, com os dados que as regras de cada um citam, e o dado em que o pedido de isenção registra a
/// escolha de fundamentos, que fica fora da regra do campo produtor. É montada da configuração que congela na
/// publicação, e nunca do cadastro vivo.
/// </summary>
public sealed record ColetaDoFormulario(
    FormularioDeclarado Formulario,
    IReadOnlyList<ItemDoGrafo> Itens,
    IReadOnlyList<GrupoDoGrafo> Grupos,
    IReadOnlyList<PaginaDoGrafo> Secoes,
    IReadOnlyList<TermoDoGrafo> Termos,
    string? DadoDaEscolhaDeFundamentos = null,
    IReadOnlyList<RegraDoFormulario>? Regras = null)
{
    /// <summary>
    /// A coleta de cada formulário da configuração, na ordem canônica dos formulários: a posição de cada coleta na lista é a
    /// que as recusas usam para apontar o formulário.
    /// </summary>
    public static IReadOnlyList<ColetaDoFormulario> DosFormularios(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return [.. OrdemDaConfiguracao.Formularios(configuracao.Coleta.Formularios).Select(formulario => De(configuracao, formulario))];
    }

    /// <summary>A coleta do formulário na configuração: os campos, os grupos, as seções e os termos que pertencem a ele, na ordem do documento.</summary>
    internal static ColetaDoFormulario De(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(formulario);

        FormularioProcesso[] doFormulario = [formulario];
        ColetaDoFormulario coleta = new(
            formulario.Declarado,
            [.. OrdemDaConfiguracao.Campos(configuracao.Coleta.ItensDo(formulario), doFormulario).Select(static item => item.ParaGrafo())],
            [.. OrdemDaConfiguracao.Grupos(configuracao.Coleta.GruposDo(formulario), doFormulario).Select(static grupo => grupo.ParaGrafo())],
            [.. formulario.Paginas.Select(static pagina => pagina.ParaGrafo())],
            [.. OrdemDaConfiguracao.TermosDoFormulario(configuracao.Coleta.TermosDo(formulario)).Select(static termo => termo.ParaGrafo())]);

        return coleta with { Regras = RegrasDoFormularioDaConfiguracao.De(configuracao, formulario, coleta) };
    }

    internal static ColetaDoFormulario DaCopia(FormularioProcesso novo, CopiaDeModeloDeFormulario copia) =>
        new(novo.Declarado, [.. copia.Conteudo.Itens.Select(static item => item.ParaGrafo())],
            [.. copia.Conteudo.Grupos.Select(static grupo => grupo.ParaGrafo())],
            [.. copia.Conteudo.Paginas.Select(static pagina => pagina.ParaGrafo())],
            [.. copia.Conteudo.Termos.Select(static termo => termo.ParaGrafo())]);

    internal static ColetaDoFormulario DasPaginas(FormularioDeclarado declarado, IReadOnlyList<PaginaDoFormulario> paginas) =>
        new(declarado, [], [], [.. paginas.Select(static pagina => pagina.ParaGrafo())], []);

    internal static ColetaDoFormulario DosItens(FormularioDeclarado declarado, IReadOnlyList<DadoColetado> itens, IReadOnlyList<GrupoColetado> grupos) =>
        new(declarado, [.. itens.Select(static item => item.ParaGrafo())], [.. grupos.Select(static grupo => grupo.ParaGrafo())], [], []);

    internal static ColetaDoFormulario DosTermos(FormularioDeclarado declarado, IReadOnlyList<TermoExigidoFormulario> termos) =>
        new(declarado, [], [], [], [.. termos.Select(static termo => termo.ParaGrafo())]);

    /// <summary>Os dados dos campos de resposta única do formulário, sem os campos dos grupos repetíveis, que têm uma resposta por ocorrência.</summary>
    public IEnumerable<string> DadosDosItens => Itens.Select(static item => item.DadoCodigo);

    /// <summary>
    /// Os campos do formulário que produzem dado, inclusive os dos grupos repetíveis, cada um com o caminho dele no formulário
    /// (<c>itens[2].dadoCodigo</c>, <c>grupos[0].subitens[1].dadoCodigo</c>), pela posição na ordem do documento.
    /// </summary>
    public IEnumerable<CampoComCaminho> CamposComCaminho =>
    [
        .. Itens.Select(static (item, posicao) => new CampoComCaminho($"itens[{posicao}].dadoCodigo", item.DadoCodigo)),
        .. Grupos.SelectMany(static (grupo, g) => grupo.Subitens.Select((campo, c) => new CampoComCaminho($"grupos[{g}].subitens[{c}].dadoCodigo", campo.DadoCodigo))),
    ];

    /// <summary>Os dados que o formulário produz: os dos campos e o da escolha de fundamentos.</summary>
    public IEnumerable<string> DadosProduzidos => DadoDaEscolhaDeFundamentos is null ? DosCampos : DosCampos.Append(DadoDaEscolhaDeFundamentos);

    private IEnumerable<string> DosCampos => CamposComCaminho.Select(static campo => campo.CodigoDoDado);

    public bool Produz(string dado) => DadosProduzidos.Contains(dado, StringComparer.Ordinal);

    /// <summary>O código do grupo repetível de que o dado é campo, ou nulo quando o dado não é campo de grupo.</summary>
    public string? GrupoDoCampo(string dado) =>
        Grupos.FirstOrDefault(grupo => grupo.Subitens.Any(campo => string.Equals(campo.DadoCodigo, dado, StringComparison.Ordinal)))?.Codigo;

    /// <summary>As regras do formulário que citam dados, cada uma com o caminho dela no formulário e a posição de cada citação.</summary>
    public IReadOnlyList<RegraDoFormulario> Regras { get; init; } = Regras ?? [];

    public bool ColetaGrupo(string codigoDoGrupo) => Grupos.Any(grupo => string.Equals(grupo.Codigo, codigoDoGrupo, StringComparison.Ordinal));
}
