namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class AprovacaoDoDocumentoTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void RegistrarVerificado_DadosInvalidos_PreservaEstado(int defeito)
    {
        DocumentoAPublicar documento = Criar();
        long tamanho = defeito == 0 ? 0 : 1;
        string hash = defeito == 1 ? "invalido" : new string('a', 64);
        string chave = defeito == 2 ? "outra" : documento.ChaveDefinitivaPrevista;
        Action acao = () => documento.RegistrarVerificado(tamanho, hash, DateTimeOffset.UnixEpoch, chave);
        acao.Should().Throw<ArgumentException>();
        documento.Situacao.Should().Be(StatusArquivoEnviado.EmVerificacao);
        documento.HashSha256.Should().BeNull();
    }

    [Fact]
    public void RegistrarVerificado_DadosValidos_Confirma()
    {
        DocumentoAPublicar documento = Criar();
        documento.RegistrarVerificado(1, new string('a', 64), DateTimeOffset.UnixEpoch, documento.ChaveDefinitivaPrevista).Should().BeTrue();
        documento.Situacao.Should().Be(StatusArquivoEnviado.Confirmado);
    }

    private static DocumentoAPublicar Criar()
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(Guid.NewGuid(), FinalidadeDoDocumento.AnexoDoEdital,
            "documento", TiposDeMidiaDeArquivo.Pdf, new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), TimeSpan.Zero).Value!;
        documento.EnviarParaVerificacao("etag");
        return documento;
    }
}
