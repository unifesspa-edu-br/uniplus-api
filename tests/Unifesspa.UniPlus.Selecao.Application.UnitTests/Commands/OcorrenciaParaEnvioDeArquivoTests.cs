namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class OcorrenciaParaEnvioDeArquivoTests
{
    [Fact]
    public async Task Iniciar_OcorrenciaNaoGravada_Recusa()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = cenario.Rascunho();
        (await cenario.Iniciar(cenario.Certidao, "pessoa-1")).Error!.Code
            .Should().Be(DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida);
    }
}
