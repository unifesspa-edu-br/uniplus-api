namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Entradas;

internal static class DadosRecusadosDaAplicacao
{
    internal static IReadOnlySet<string> Obter(FormularioSelecionado formulario, IEnumerable<FieldError> recusas, ContextoDoCatalogo contexto)
    {
        HashSet<string> dados = new(recusas.Select(static r => r.Origem).OfType<string>(), StringComparer.Ordinal);
        dados.UnionWith(contexto.DadosDeModalidadeSemConferenciaDeValor);
        HashSet<string> itens = new(formulario.Itens.Itens.Select(static i => i.DadoCodigo), StringComparer.Ordinal);
        dados.UnionWith(formulario.Itens.Entradas.Select(static i => i.DadoCodigo).Where(c => c is not null && !itens.Contains(c)));
        HashSet<string> grupos = new(formulario.Grupos.Grupos.Select(static g => g.Codigo), StringComparer.Ordinal);
        foreach (GrupoColetadoInput grupo in formulario.Grupos.Entradas.Where(g => !grupos.Contains(g.Codigo)))
            dados.UnionWith((grupo.Subitens ?? []).Select(static i => i.DadoCodigo).Append(grupo.Codigo).OfType<string>());
        return dados;
    }
}
