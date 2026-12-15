namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Text.Json.Nodes;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

/// <summary>O esquema do documento com só o que a comparação precisa saber: as listas de fases e de etapas são de partes com chave.</summary>
internal static class EsquemaDoDocumentoDeTeste
{
    internal static FormaDoNo Forma { get; } = Raiz();

    internal static IEsquemaDoDocumentoDaConfiguracao ComFasesEEtapasPorChave()
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);

        return esquema;
    }

    private static FormaDoNo Raiz()
    {
        FormaDoNo cronograma = Objeto(new() { ["fases"] = ListaDePartesComChave("fase") });

        return Objeto(new()
        {
            ["cronograma"] = cronograma,
            ["etapas"] = ListaDePartesComChave("etapa"),
            ["formularios"] = new FormaDoNo([], [], false, null, () => new Dictionary<string, FormaDoNo>(),
                () => new FormaDoNo([], [], false, null, () => new Dictionary<string, FormaDoNo>(), () => null, "codigo")),
            ["documentosExigidos"] = Objeto(new() { ["exigencias"] = ListaDePartesComChave("exigencia") })
        });
    }

    private static FormaDoNo ListaDePartesComChave(string tipo)
    {
        FormaDoNo parte = new([], [], false, new ParteComChave(tipo, EscopoDaChave.Documento), () => new Dictionary<string, FormaDoNo>(), () => null);

        return new FormaDoNo([], [], false, null, () => new Dictionary<string, FormaDoNo>(), () => parte);
    }

    private static FormaDoNo Objeto(Dictionary<string, FormaDoNo> propriedades) =>
        new([], [], false, null, () => propriedades, () => null);
}
