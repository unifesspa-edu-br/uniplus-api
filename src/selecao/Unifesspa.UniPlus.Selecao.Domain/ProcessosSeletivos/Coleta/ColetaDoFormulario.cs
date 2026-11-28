namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A visão da coleta de um formulário do processo (UNI-REQ-0144, UNI-REQ-0145, UNI-REQ-0146): o formulário
/// declarado, os campos com o fato que cada um produz, os grupos repetíveis com os campos deles, as seções
/// e os termos, com os fatos que as regras de cada um citam, e o fato em que o pedido de isenção registra a
/// escolha de fundamentos, que fica fora da regra do campo produtor. É montada da configuração que congela na
/// publicação, e nunca do cadastro vivo.
/// </summary>
public sealed record ColetaDoFormulario(
    FormularioDeclarado Formulario,
    IReadOnlyList<ItemDoGrafo> Itens,
    IReadOnlyList<GrupoDoGrafo> Grupos,
    IReadOnlyList<PaginaDoGrafo> Secoes,
    IReadOnlyList<TermoDoGrafo> Termos,
    string? FatoDaEscolhaDeFundamentos = null)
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
        return new(
            formulario.Declarado,
            [.. OrdemDaConfiguracao.Campos(configuracao.Coleta.ItensDo(formulario), doFormulario).Select(static item => item.ParaGrafo())],
            [.. OrdemDaConfiguracao.Grupos(configuracao.Coleta.GruposDo(formulario), doFormulario).Select(static grupo => grupo.ParaGrafo())],
            [.. OrdemDaConfiguracao.Paginas(formulario.Paginas).Select(static pagina => pagina.ParaGrafo())],
            [.. OrdemDaConfiguracao.TermosDoFormulario(configuracao.Coleta.TermosDo(formulario)).Select(static termo => termo.ParaGrafo())]);
    }

    /// <summary>Os fatos dos campos de resposta única do formulário, sem os campos dos grupos repetíveis, que têm uma resposta por ocorrência.</summary>
    public IEnumerable<string> FatosDosItens => Itens.Select(static item => item.FatoCodigo);

    /// <summary>
    /// Os campos do formulário que produzem dado, inclusive os dos grupos repetíveis, cada um com o caminho dele no formulário
    /// (<c>itens[2].fatoCodigo</c>, <c>grupos[0].subitens[1].fatoCodigo</c>), pela posição na ordem do documento.
    /// </summary>
    public IEnumerable<CampoComCaminho> CamposComCaminho =>
    [
        .. Itens.Select(static (item, posicao) => new CampoComCaminho($"itens[{posicao}].fatoCodigo", item.FatoCodigo)),
        .. Grupos.SelectMany(static (grupo, g) => grupo.Subitens.Select((campo, c) => new CampoComCaminho($"grupos[{g}].subitens[{c}].fatoCodigo", campo.FatoCodigo))),
    ];

    /// <summary>Os fatos que o formulário produz: os dos campos e o da escolha de fundamentos.</summary>
    public IEnumerable<string> FatosProduzidos => FatoDaEscolhaDeFundamentos is null ? DosCampos : DosCampos.Append(FatoDaEscolhaDeFundamentos);

    private IEnumerable<string> DosCampos => CamposComCaminho.Select(static campo => campo.CodigoDoDado);

    public bool Produz(string fato) => FatosProduzidos.Contains(fato, StringComparer.Ordinal);

    /// <summary>O código do grupo repetível de que o fato é campo, ou nulo quando o fato não é campo de grupo.</summary>
    public string? GrupoDoCampo(string fato) =>
        Grupos.FirstOrDefault(grupo => grupo.Subitens.Any(campo => string.Equals(campo.FatoCodigo, fato, StringComparison.Ordinal)))?.Codigo;

    /// <summary>
    /// As regras do formulário que citam fatos, cada uma com o caminho que a identifica no documento, pela posição de cada parte:
    /// exibição e obrigatoriedade dos campos, dos grupos e dos campos dos grupos, exibição das seções e condição dos termos.
    /// </summary>
    public IEnumerable<RegraDoFormulario> Regras =>
    [
        .. Itens.Select(static (item, posicao) => new RegraDoFormulario($"itens[{posicao}]", item.FatosCitados, null)),
        .. Grupos.Select(static (grupo, posicao) => new RegraDoFormulario($"grupos[{posicao}]", grupo.FatosCitados, null)),
        .. Grupos.SelectMany(static (grupo, g) => grupo.Subitens.Select((campo, c) => new RegraDoFormulario($"grupos[{g}].subitens[{c}]", campo.FatosCitados, grupo.Codigo))),
        .. Secoes.Select(static (secao, posicao) => new RegraDoFormulario($"paginas[{posicao}]", secao.FatosCitados, null)),
        .. Termos.Select(static (termo, posicao) => new RegraDoFormulario($"termos[{posicao}]", termo.FatosCitados, null)),
    ];

    public bool ColetaGrupo(string codigoDoGrupo) => Grupos.Any(grupo => string.Equals(grupo.Codigo, codigoDoGrupo, StringComparison.Ordinal));
}
