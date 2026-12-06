namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ModelosDeDocumento;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AcumulacaoDaConfirmacaoTests
{
    [Fact]
    public void EnviarParaVerificacao_ETagAusenteESituacaoEFormatoInvalidos_AcumulaRecusas()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), TimeSpan.Zero).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        Result resultado = modelo.EnviarParaVerificacao(arquivo, null);
        resultado.Errors.Should().HaveCount(3);
        resultado.Errors.Should().Contain(e => e.Field == "etag");
        resultado.Errors.Should().Contain(e => e.Error.Code == ModeloDeDocumentoDoCadastroErrorCodes.StatusInvalidoParaConfirmacao);
        resultado.Errors.Should().Contain(e => e.Error.Code == ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo);
    }
}
