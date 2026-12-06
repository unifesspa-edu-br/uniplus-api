namespace Unifesspa.UniPlus.Verificador.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class TiposDeMidiaNaPromocaoTests
{
    [Theory]
    [InlineData(FormatoDoArquivo.Docx, "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData(FormatoDoArquivo.Xlsx, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData(FormatoDoArquivo.Odt, "application/vnd.oasis.opendocument.text")]
    [InlineData(FormatoDoArquivo.Ods, "application/vnd.oasis.opendocument.spreadsheet")]
    public async Task Promocao_DocumentoEditavel_UsaTipoDeMidiaOficial(FormatoDoArquivo formato, string tipoDeMidia)
    {
        ArmazenamentoFalso armazenamento = new() { Envio = Cenario.EnvioComETag(Cenario.ETag), Conteudo = [0x50, 0x4B, 0x03, 0x04] };
        PedidoDeVerificacaoDeArquivo pedido = Cenario.Pedido() with { FormatoDeclarado = formato };
        ResultadoDaVerificacaoDeArquivo resultado = await Cenario.Handler(armazenamento, new ClamdFalso()).Verificar(pedido, CancellationToken.None);
        resultado.Veredicto.Should().Be(VeredictoDaVerificacao.Verificado);
        armazenamento.ContentTypePromovido.Should().Be(tipoDeMidia);
    }

    [Theory]
    [InlineData(FormatoDoArquivo.Jpeg, "image/jpeg", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 })]
    [InlineData(FormatoDoArquivo.Png, "image/png", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })]
    public async Task Promocao_Imagem_PreservaTipoDeMidia(FormatoDoArquivo formato, string tipoDeMidia, byte[] conteudo)
    {
        ArmazenamentoFalso armazenamento = new() { Envio = Cenario.EnvioComETag(Cenario.ETag), Conteudo = conteudo };
        PedidoDeVerificacaoDeArquivo pedido = Cenario.Pedido() with { FormatoDeclarado = formato };
        await Cenario.Handler(armazenamento, new ClamdFalso()).Verificar(pedido, CancellationToken.None);
        armazenamento.ContentTypePromovido.Should().Be(tipoDeMidia);
    }
}
