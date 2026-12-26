namespace Unifesspa.UniPlus.Application.Abstractions.UnitTests.ArquivosEnviados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Verificador.Contratos;

using Formatos = Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados.FormatosDoContratoDoVerificador;

public sealed class TraducoesDaVerificacaoTests
{
    [Theory]
    [InlineData(FormatoDeArquivo.Pdf, FormatoDoArquivo.Pdf)]
    [InlineData(FormatoDeArquivo.Docx, FormatoDoArquivo.Docx)]
    [InlineData(FormatoDeArquivo.Xlsx, FormatoDoArquivo.Xlsx)]
    [InlineData(FormatoDeArquivo.Odt, FormatoDoArquivo.Odt)]
    [InlineData(FormatoDeArquivo.Ods, FormatoDoArquivo.Ods)]
    public void Formatos_ValoresTraduzidos_ConservamFormato(FormatoDeArquivo dominio, FormatoDoArquivo contrato)
    {
        Formatos.ParaContrato(dominio).Should().Be(contrato);
        Formatos.DoContrato(contrato).Should().Be(dominio);
    }

    [Theory]
    [InlineData(FormatoDoArquivo.NaoDefinido)]
    [InlineData(FormatoDoArquivo.Jpeg)]
    [InlineData(FormatoDoArquivo.Png)]
    [InlineData((FormatoDoArquivo)999)]
    public void Formatos_ContratoSemEquivalente_RetornaNulo(FormatoDoArquivo formato) =>
        Formatos.DoContrato(formato).Should().BeNull();

    [Theory]
    [InlineData(MotivoDaRecusa.TamanhoExcedido, MotivoDeRecusaDoArquivo.TamanhoExcedido)]
    [InlineData(MotivoDaRecusa.FormatoNaoCorresponde, MotivoDeRecusaDoArquivo.FormatoNaoCorresponde)]
    [InlineData(MotivoDaRecusa.PdfComSenha, MotivoDeRecusaDoArquivo.PdfComSenha)]
    [InlineData(MotivoDaRecusa.NaoPassouNaVerificacaoDeSeguranca, MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca)]
    [InlineData(MotivoDaRecusa.OriginalNaoCorresponde, MotivoDeRecusaDoArquivo.NaoEOArquivoGerado)]
    [InlineData(MotivoDaRecusa.OriginalSemAcrescimo, MotivoDeRecusaDoArquivo.SemAssinatura)]
    [InlineData(MotivoDaRecusa.NaoSeAplica, null)]
    [InlineData((MotivoDaRecusa)999, null)]
    public void Motivos_ValorDoContrato_RetornaEquivalente(MotivoDaRecusa contrato, MotivoDeRecusaDoArquivo? dominio) =>
        MotivosDeRecusaDoArquivo.DoContrato(contrato).Should().Be(dominio);
}
