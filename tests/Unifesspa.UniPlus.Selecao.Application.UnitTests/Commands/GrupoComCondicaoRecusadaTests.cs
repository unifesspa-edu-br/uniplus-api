namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class GrupoComCondicaoRecusadaTests
{
    [Theory]
    [InlineData(false, "exibicao")]
    [InlineData(true, "obrigatoriedade.predicado")]
    public void Ler_CondicaoMalformadaEAutorreferencia_RecusaAmbas(bool obrigatorio, string caminho)
    {
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> condicoes =
            [[new("BAIXA_RENDA", "INVALIDO", JsonSerializer.SerializeToElement(true)),
              new("PARENTESCO_MEMBRO_FAMILIA", "IGUAL", JsonSerializer.SerializeToElement("OUTRO"))]];
        GrupoColetadoInput grupo = Composicao();
        grupo = grupo with { Regras = obrigatorio ? new(new("QUANDO", condicoes), null) : new(new("SEMPRE"), condicoes) };
        GruposLidos lidos = LeituraDosItensDoFormulario.LerGrupos([grupo], ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed()));
        lidos.Erros.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ($"grupos[0].regras.{caminho}[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ($"grupos[0].regras.{caminho}", GrupoFormularioErrorCodes.RegraAutorreferente));
    }
}
