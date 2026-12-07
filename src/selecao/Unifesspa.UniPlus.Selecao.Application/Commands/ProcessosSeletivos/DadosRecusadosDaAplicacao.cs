namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Errors;

internal static class DadosRecusadosDaAplicacao
{
    internal static IReadOnlySet<string> Obter(FormularioSelecionado formulario, IReadOnlyList<FieldError> recusas, ContextoDoCatalogo contexto)
    {
        HashSet<string> dados = new(recusas.Where(static r => r.Field == PosicaoNoModelo.Campo || !r.Error.Code.StartsWith("PredicadoDnf.", StringComparison.Ordinal)
            || r.Error.Code == PredicadoDnfErrorCodes.DadoDesconhecido).Select(static r => r.Origem).OfType<string>(), StringComparer.Ordinal);
        if (recusas.Any(static r => r.Error.Code == AplicacaoDeModeloErrorCodes.SemDistribuicaoDeVagas))
            dados.UnionWith(contexto.DadosDeModalidadeSemConferenciaDeValor);
        dados.UnionWith(ResolucaoDosItensNoCatalogo.CodigosRecusados(formulario.Itens.Entradas, formulario.Itens.Itens,
            formulario.Grupos.Entradas, formulario.Grupos.Grupos));
        return dados;
    }
}
