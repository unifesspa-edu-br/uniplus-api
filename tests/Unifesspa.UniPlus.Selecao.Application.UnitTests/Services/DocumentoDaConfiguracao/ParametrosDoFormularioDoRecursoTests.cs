namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ParametrosDoFormularioDoRecursoTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("RECURSO")]
    [InlineData("formato invalido")]
    public void ParametrosDoRecurso_CampoOpcional_CopiaTextoParaODominio(string? codigo)
    {
        JsonObject recurso = new() { ["formularioCodigo"] = codigo };

        ParametrosDeclaradosDoRecurso parametros = PartesComunsDoDocumentoLidas.ParametrosDoRecurso(recurso);

        parametros.FormularioCodigo.Should().Be(codigo);
        parametros.Conferir().Recusas.Any(r => r.Motivo == MotivoDaRecusaDosParametros.FormularioDoRecursoComFormatoInvalido)
            .Should().Be(codigo == "formato invalido");
    }
}
