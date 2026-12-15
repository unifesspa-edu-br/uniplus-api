namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

public sealed class EnvioComOCadastroEmAnaliseNoDocumentoTests
{
    [Fact]
    public void Formularios_ComDeclaracoesEAusencia_CopiamOsValores()
    {
        DeclaracoesDoDocumento lidas = DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(
            """{ "formularios": [ { "permiteEnviarComOCadastroEmAnalise": true }, { "permiteEnviarComOCadastroEmAnalise": false }, {} ] }""")!.AsObject());

        lidas.Formularios.Select(static formulario => formulario.PermiteEnviarComOCadastroEmAnalise).Should().Equal(true, false, null);
    }
}
