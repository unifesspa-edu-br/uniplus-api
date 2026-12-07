namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Kernel.Results;

internal static class DadosRecusadosDaAplicacao
{
    internal static IReadOnlySet<string> Obter(FormularioSelecionado formulario, IEnumerable<FieldError> recusas, ContextoDoCatalogo contexto)
    {
        HashSet<string> dados = new(recusas.Select(static r => r.Origem).OfType<string>(), StringComparer.Ordinal);
        dados.UnionWith(contexto.DadosDeModalidadeSemConferenciaDeValor);
        dados.UnionWith(ResolucaoDosItensNoCatalogo.CodigosRecusados(formulario.Itens.Entradas, formulario.Itens.Itens,
            formulario.Grupos.Entradas, formulario.Grupos.Grupos));
        return dados;
    }
}
