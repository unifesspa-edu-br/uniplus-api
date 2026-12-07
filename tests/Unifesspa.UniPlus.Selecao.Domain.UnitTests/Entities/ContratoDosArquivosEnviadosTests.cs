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
        enviado.ChaveDefinitivaPrevista.Should().Be(documento.ChaveDefinitivaPrevista);
        enviado.FormatoDoConteudo.Should().Be(formato);
        enviado.TamanhoMaximoBytes.Should().Be(20 * 1024 * 1024);
    }


}
