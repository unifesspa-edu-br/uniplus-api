namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using AwesomeAssertions;

public sealed class MensagensDaVerificacaoDoArquivoTests
{
    [Theory]
    [InlineData(2621440, "2,5 MB")]
    [InlineData(1536, "1,5 KB")]
    public void TamanhoFormatado_ValorFracionario_UsaSeparadorDecimalBrasileiro(long bytes, string esperado) =>
        MensagensDaVerificacaoDoArquivo.TamanhoFormatado(bytes).Should().Be(esperado);

    [Theory]
    [InlineData(1054867, "1 MB")]
    [InlineData(1025, "1 KB")]
    public void TamanhoFormatado_LimiteComFracao_ArredondaParaBaixo(long bytes, string esperado) =>
        MensagensDaVerificacaoDoArquivo.TamanhoFormatado(bytes).Should().Be(esperado);

    [Theory]
    [InlineData(MotivoDeRecusaDoArquivo.TamanhoExcedido, "Este arquivo passa do tamanho máximo de 1,5 MB para este documento. Envie um arquivo menor.")]
    [InlineData(MotivoDeRecusaDoArquivo.FormatoNaoCorresponde, "O conteúdo deste arquivo não corresponde ao formato DOCX. Envie o arquivo original.")]
    [InlineData(MotivoDeRecusaDoArquivo.PdfComSenha, "Este PDF está protegido por senha. Envie o arquivo sem senha.")]
    [InlineData(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca, "Este arquivo não passou na verificação de segurança (antivírus) e não foi aceito. Envie outro arquivo.")]
    [InlineData(MotivoDeRecusaDoArquivo.NaoEOArquivoGerado, "Este arquivo não corresponde ao PDF que o sistema gerou para esta parte da lista. Ele pode ser outro arquivo, ter sido alterado ou ter sido assinado em um programa que grava o arquivo de novo, como o Adobe Acrobat Reader. Baixe de novo o arquivo desta parte, assine pelo assinador do gov.br e envie.")]
    [InlineData(MotivoDeRecusaDoArquivo.SemAssinatura, "Este é o arquivo gerado, sem nada acrescentado. Assine e devolva o arquivo assinado.")]
    public void DaRecusa_Motivo_RetornaMensagem(MotivoDeRecusaDoArquivo motivo, string esperada) =>
        MensagensDaVerificacaoDoArquivo.DaRecusa(motivo, "DOCX", 1572864).Should().Be(esperada);

    [Theory]
    [InlineData(MotivoDeRecusaDoArquivo.TamanhoExcedido, "Este arquivo passa do tamanho máximo de 1,5 MB para este documento.")]
    [InlineData(MotivoDeRecusaDoArquivo.FormatoNaoCorresponde, "O conteúdo deste arquivo não corresponde ao formato PDF.")]
    [InlineData(MotivoDeRecusaDoArquivo.PdfComSenha, "Este PDF está protegido por senha.")]
    [InlineData(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca, "Este arquivo não passou na verificação de segurança (antivírus) e não foi aceito.")]
    public void ExplicacaoDaRecusa_Motivo_NaoPedeNovoEnvio(MotivoDeRecusaDoArquivo motivo, string esperada) =>
        MensagensDaVerificacaoDoArquivo.ExplicacaoDaRecusa(motivo, "PDF", 1572864).Should().Be(esperada);

    [Theory]
    [InlineData(6000, "5,85 KB")]
    [InlineData(9, "9 bytes")]
    public void DaRecusa_LimitePequeno_UsaUnidadeAdequada(long bytes, string limite) =>
        MensagensDaVerificacaoDoArquivo.DaRecusa(MotivoDeRecusaDoArquivo.TamanhoExcedido, "PDF", bytes)
            .Should().Be($"Este arquivo passa do tamanho máximo de {limite} para este documento. Envie um arquivo menor.");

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
