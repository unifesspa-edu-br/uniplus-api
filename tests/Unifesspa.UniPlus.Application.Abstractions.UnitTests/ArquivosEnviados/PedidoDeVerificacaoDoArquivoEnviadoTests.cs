namespace Unifesspa.UniPlus.Application.Abstractions.UnitTests.ArquivosEnviados;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class PedidoDeVerificacaoDoArquivoEnviadoTests
{
    [Theory]
    [InlineData(FormatoDeArquivo.Pdf, FormatoDoArquivo.Pdf, DestinoDoResultado.Configuracao)]
    [InlineData(FormatoDeArquivo.Docx, FormatoDoArquivo.Docx, DestinoDoResultado.DocumentosAPublicar)]
    [InlineData(FormatoDeArquivo.Xlsx, FormatoDoArquivo.Xlsx, DestinoDoResultado.Configuracao)]
    [InlineData(FormatoDeArquivo.Odt, FormatoDoArquivo.Odt, DestinoDoResultado.DocumentosAPublicar)]
    [InlineData(FormatoDeArquivo.Ods, FormatoDoArquivo.Ods, DestinoDoResultado.Configuracao)]
    public void De_ArquivoComETag_TransportaDados(FormatoDeArquivo formato, FormatoDoArquivo esperado, DestinoDoResultado destino)
    {
        IArquivoEnviado arquivo = Arquivo(formato);
        PedidoDeVerificacaoDeArquivo pedido = PedidoDeVerificacaoDoArquivoEnviado.De(arquivo, destino);
        pedido.ArquivoId.Should().Be(arquivo.Id);
        pedido.ChaveDeEnvio.Should().Be(arquivo.ObjectKey);
        pedido.ETag.Should().Be(arquivo.ETag);
        pedido.ChaveDefinitiva.Should().Be(arquivo.ChaveDefinitivaPrevista);
        pedido.FormatoDeclarado.Should().Be(esperado);
        pedido.TamanhoMaximoBytes.Should().Be(arquivo.TamanhoMaximoBytes);
        pedido.Destino.Should().Be(destino);
    }

    [Fact]
    public void De_ArquivoSemETag_RecusaMontagem()
    {
        IArquivoEnviado arquivo = Arquivo(FormatoDeArquivo.Pdf);
        arquivo.ETag.Returns((string?)null);
        Action montar = () => PedidoDeVerificacaoDoArquivoEnviado.De(arquivo, DestinoDoResultado.Configuracao);
        montar.Should().Throw<InvalidOperationException>().WithMessage($"*{arquivo.Id}*ETag*");
    }

    [Fact]
    public void De_ArquivoNulo_RecusaMontagem()
    {
        Action montar = () => PedidoDeVerificacaoDoArquivoEnviado.De(null!, DestinoDoResultado.Configuracao);
        montar.Should().Throw<ArgumentNullException>();
    }

    private static IArquivoEnviado Arquivo(FormatoDeArquivo formato)
    {
        IArquivoEnviado arquivo = Substitute.For<IArquivoEnviado>();
        arquivo.Id.Returns(Guid.NewGuid());
        arquivo.ObjectKey.Returns("envio");
        arquivo.ETag.Returns("etag");
        arquivo.ChaveDefinitivaPrevista.Returns("definitiva");
        arquivo.FormatoDoConteudo.Returns(formato);
        arquivo.TamanhoMaximoBytes.Returns(12345);
        return arquivo;
    }
}
