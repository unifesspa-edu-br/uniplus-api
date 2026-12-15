namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;

public sealed class GrupoComCondicaoRecusadaTests
{
    [Theory]
    [InlineData(false, "exibicao")]
    [InlineData(true, "obrigatoriedade/quando")]
    public void Ler_CondicaoMalformadaEAutorreferencia_RecusaAmbas(bool obrigatorio, string caminho)
    {
        IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>> condicoes =
            [[new(Renda, "INVALIDO", JsonSerializer.SerializeToElement(1)), new(RendaDoMembro, "IGUAL", JsonSerializer.SerializeToElement(1))]];
        GrupoNoDocumento grupo = Grupo(0, "FAMILIARES", 1, Item(0, RendaDoMembro, 0));
        grupo = obrigatorio ? grupo with { Obrigatoriedade = new("QUANDO", condicoes) } : grupo with { Exibicao = condicoes };
        ColetaLida lida = Ler(DoFormulario(0).ComGrupos(grupo));
        Causas(lida).Should().Equal(
            ($"/formularios/0/grupos/0/{caminho}/0/0/operador", "CondicaoDnf.OperadorInvalido"),
            ($"/formularios/0/grupos/0/{caminho}", GrupoFormularioErrorCodes.RegraAutorreferente));
    }
}
