namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class ContratoDosArquivosEnviadosTests
{
    [Theory]
    [InlineData(TiposDeMidiaDeArquivo.Pdf, FormatoDeArquivo.Pdf)]
    [InlineData(TiposDeMidiaDeArquivo.Docx, FormatoDeArquivo.Docx)]
    [InlineData(TiposDeMidiaDeArquivo.Odt, FormatoDeArquivo.Odt)]
    public void IArquivoEnviado_DocumentoAPublicar_ExpoeDados(string tipo, FormatoDeArquivo formato)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(Guid.NewGuid(), FinalidadeDoDocumento.AnexoDoEdital,
            "documento", tipo, new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), TimeSpan.Zero).Value!;
        documento.EnviarParaVerificacao("etag").IsSuccess.Should().BeTrue();
        IArquivoEnviado enviado = documento;
        enviado.ETag.Should().Be("etag");
        enviado.ChaveDefinitivaPrevista.Should().Be(documento.ChaveDaCopiaGravada);
        enviado.FormatoDoConteudo.Should().Be(formato);
        enviado.TamanhoMaximoBytes.Should().Be(20 * 1024 * 1024);
    }

    [Theory]
    [InlineData("DOCX", FormatoDeArquivo.Docx)]
    [InlineData("ODT", FormatoDeArquivo.Odt)]
    public void IArquivoEnviado_ModeloDaSelecao_ExpoeDadosSemETag(string token, FormatoDeArquivo formato)
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.IniciarPendente(Guid.NewGuid(), "modelo", token, new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), TimeSpan.Zero).Value!;
        IArquivoEnviado enviado = modelo;
        enviado.ETag.Should().BeNull();
        enviado.ChaveDefinitivaPrevista.Should().Be(modelo.ChaveDaCopiaGravada);
        enviado.FormatoDoConteudo.Should().Be(formato);
        enviado.TamanhoMaximoBytes.Should().Be(10 * 1024 * 1024);
    }
}
