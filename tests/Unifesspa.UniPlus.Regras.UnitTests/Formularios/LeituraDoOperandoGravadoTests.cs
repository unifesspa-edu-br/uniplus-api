namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Serializacao;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class LeituraDoOperandoGravadoTests
{
    [Theory]
    [InlineData("ALGUM_DE")]
    [InlineData("NENHUM_DE")]
    public void DeJson_OperandoGravadoVazio_ConservaLista(string operador)
    {
        using JsonDocument documento = JsonDocument.Parse($$"""[[{"codigoDoDado":"DADO","operador":"{{operador}}","valor":[]}]]""");
        Result<PredicadoDnf> lido = PredicadoDnfJson.DeJson(documento.RootElement);
        lido.IsSuccess.Should().BeTrue();
        lido.Value!.Clausulas.Single().Condicoes.Single().Valor.GetArrayLength().Should().Be(0);
    }
}
