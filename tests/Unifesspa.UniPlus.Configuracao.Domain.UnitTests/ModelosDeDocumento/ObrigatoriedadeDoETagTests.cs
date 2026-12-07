namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ModelosDeDocumento;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ObrigatoriedadeDoETagTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void EnviarParaVerificacao_ETagAusente_RecusaComoObrigatorio(string? etag)
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), TimeSpan.Zero).Value!;
        Result resultado = modelo.EnviarParaVerificacao(arquivo, etag);
        resultado.Errors.Should().ContainSingle(e => e.Field == "etag" && e.Error.Code == CodigosDeValidacao.Obrigatorio);
    }
}
