namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ConferenciaDasPaginasNaCriacao
{
    // A exibição de cada seção cita só o que o formulário conhece antes dela, com os itens atuais ou,
    // na criação, com os que o formulário recebe ao nascer.
    internal static IEnumerable<FieldError> Conferir(
        ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado,
        IReadOnlyList<PaginaDoFormulario> paginas, IReadOnlyList<DadoColetado>? itensDaCriacao, CatalogoDosDadosCitados catalogo)
    {
        IReadOnlyList<FieldError> fase = ConferenciaDaFaseDosDadosCalculados.Conferir(
            ConhecimentoDosDados.Da(configuracao, catalogo), ColetaDoFormulario.DasPaginas(declarado, paginas));
        DadoColetado[] itens = [.. itensDaCriacao ?? []];
        DependenciasDoFormulario dependencias = CitacoesDosFormularios.DependenciasDe(configuracao, declarado, itens, catalogo);
        return [.. fase, .. ConferirOrdem(paginas, itens, dependencias, fase)];
    }

    private static IEnumerable<FieldError> ConferirOrdem(
        IReadOnlyList<PaginaDoFormulario> paginas,
        DadoColetado[] itens, DependenciasDoFormulario dependencias, IReadOnlyList<FieldError> fase)
    {
        PaginaDoGrafo[] secoes = [.. paginas.Select(static pagina => pagina.ParaGrafo())];
        ItemDoGrafo[] campos = [.. itens.Select(static item => item.ParaGrafo())];
        GrupoDoGrafo[] grupos = [];
        for (int indice = 0; indice < secoes.Length; indice++)
        {
            HashSet<string?> recusados = ConferenciaDaFaseDosDadosCalculados.DadosRecusados(fase, $"paginas[{indice}]");
            PaginaDoGrafo pagina = secoes[indice] with { DadosCitados = [.. secoes[indice].DadosCitados.Where(dado => !recusados.Contains(dado))] };
            DomainError? recusa = GrafoDoFormulario.CitacaoInvalidaDaPagina(pagina, GrafoDoFormulario.PosicaoDaPagina(pagina, secoes, campos, grupos), dependencias);
            if (recusa is not null) yield return new FieldError($"paginas[{indice}].exibicao", recusa);
        }
    }

}
