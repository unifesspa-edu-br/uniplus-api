namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

internal static class PredicadoComRecusasDeTeste
{
    public static ContextoDoCatalogo Contexto() => ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());

    public static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Condicoes() =>
    [
        [Condicao("DESCONHECIDO_UM")],
        [Condicao("BAIXA_RENDA"), Condicao("DESCONHECIDO_DOIS")],
    ];

    private static CondicaoPrecondicaoInput Condicao(string dado) => new(dado, "IGUAL", JsonSerializer.SerializeToElement(true));
}
