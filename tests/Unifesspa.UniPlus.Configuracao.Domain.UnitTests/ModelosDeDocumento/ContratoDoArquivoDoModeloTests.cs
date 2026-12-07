namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ModelosDeDocumento;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

public sealed class ContratoDoArquivoDoModeloTests
{
    [Theory]
    [InlineData("PDF", FormatoDeArquivo.Pdf)]
    [InlineData("DOCX", FormatoDeArquivo.Docx)]
    [InlineData("XLSX", FormatoDeArquivo.Xlsx)]
    [InlineData("ODT", FormatoDeArquivo.Odt)]
    [InlineData("ODS", FormatoDeArquivo.Ods)]
    public void IArquivoEnviado_EnvioParaVerificacao_ExpoeDados(string formato, FormatoDeArquivo esperado)
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "modelo", new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), TimeSpan.Zero).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag").IsSuccess.Should().BeTrue();
        IArquivoEnviado enviado = arquivo;
        enviado.ETag.Should().Be("etag");
        enviado.ChaveDefinitivaPrevista.Should().Be(arquivo.ChaveDefinitivaPrevista);
        enviado.FormatoDoConteudo.Should().Be(esperado);
        enviado.TamanhoMaximoBytes.Should().Be(10 * 1024 * 1024);
    }
}
