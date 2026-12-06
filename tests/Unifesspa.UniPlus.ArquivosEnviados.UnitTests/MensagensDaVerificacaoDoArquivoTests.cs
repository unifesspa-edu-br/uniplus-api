namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using AwesomeAssertions;

public sealed class MensagensDaVerificacaoDoArquivoTests
{
    [Theory]
    [InlineData(MotivoDeRecusaDoArquivo.TamanhoExcedido, "Este arquivo passa do tamanho máximo de 1.5 MB para este documento. Envie um arquivo menor.")]
    [InlineData(MotivoDeRecusaDoArquivo.FormatoNaoCorresponde, "O conteúdo deste arquivo não corresponde ao formato DOCX. Envie o arquivo original.")]
    [InlineData(MotivoDeRecusaDoArquivo.PdfComSenha, "Este PDF está protegido por senha. Envie o arquivo sem senha.")]
    [InlineData(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca, "Este arquivo não passou na verificação de segurança (antivírus) e não foi aceito. Envie outro arquivo.")]
    public void DaRecusa_Motivo_RetornaMensagem(MotivoDeRecusaDoArquivo motivo, string esperada) =>
        MensagensDaVerificacaoDoArquivo.DaRecusa(motivo, "DOCX", 1572864).Should().Be(esperada);

    [Theory]
    [InlineData("PDF")]
    [InlineData("JPEG")]
    [InlineData("PNG")]
    [InlineData("DOCX")]
    [InlineData("XLSX")]
    [InlineData("ODT")]
    [InlineData("ODS")]
    public void DaRecusa_FormatoIncompativel_IncluiFormato(string formato) =>
        MensagensDaVerificacaoDoArquivo.DaRecusa(MotivoDeRecusaDoArquivo.FormatoNaoCorresponde, formato, 1)
            .Should().Be($"O conteúdo deste arquivo não corresponde ao formato {formato}. Envie o arquivo original.");
}
