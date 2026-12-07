namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed record RegraNaoDeclarada(int PosicaoEnviada, PaginaDoGrafo? Pagina, PredicadoDnf? Exibicao, PredicadoDnf? PredicadoDaObrigatoriedade)
{
    public static RegraNaoDeclarada DoTermo(int posicaoEnviada, PredicadoDnf? exibicao, PredicadoDnf? predicado) =>
        new(posicaoEnviada, null, exibicao, predicado);

    public static RegraNaoDeclarada DaPagina(int posicaoEnviada, string codigo, int ordem, PredicadoDnf? exibicao) =>
        new(posicaoEnviada, new PaginaDoGrafo(codigo, ordem, []), exibicao, null);
}
