namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>
/// Que permissão deixa propor, devolver e decidir: onde uma só pessoa decide o recurso, a de julgar, que pede a designação em
/// exercício na banca; onde a banca vota, a de presidir o julgamento.
/// </summary>
public static class PermissaoDeConduzirOJulgamento
{
    /// <summary>
    /// A permissão pela forma que a versão vigente dá à banca do ato. Sem ato não há o que permitir, e o acesso é negado com
    /// qualquer das duas.
    /// </summary>
    public static PermissaoSelecao DoAto(AtoAutorizadoDaBanca? ato) => ato is { UmaSoPessoaDecide: true }
        ? PermissaoSelecao.RecursosJulgar
        : PermissaoSelecao.RecursosPresidirJulgamento;

    /// <summary>A permissão pela forma da versão que rege o julgamento, que pode não ser a da vigente.</summary>
    internal static PermissaoSelecao DaAtuacao(AtuacaoNoJulgamento atuacao) => atuacao.UmaSoPessoaDecide
        ? PermissaoSelecao.RecursosJulgar
        : PermissaoSelecao.RecursosPresidirJulgamento;
}
