namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class VerificacaoDoDocumentoAPublicarTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("a\0b")]
    public void EnviarParaVerificacao_ETagInvalido_Recusa(string? etag)
    {
        DocumentoAPublicar documento = Pendente();
        documento.EnviarParaVerificacao(etag).Errors.Should().Contain(e => e.Field == "etag");
        documento.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
        documento.ETag.Should().BeNull();
    }

    [Fact]
    public void EnviarParaVerificacao_ETagLongo_Recusa()
    {
        DocumentoAPublicar documento = Pendente();
        documento.EnviarParaVerificacao(new string('a', 201)).IsFailure.Should().BeTrue();
        documento.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
    }

    [Fact]
    public void EnviarParaVerificacao_Pendente_GravaETagNormalizado()
    {
        DocumentoAPublicar documento = Pendente();
        documento.EnviarParaVerificacao($" {new string('a', 198)} ").IsSuccess.Should().BeTrue();
        documento.ETag.Should().Be(new string('a', 198));
        documento.Situacao.Should().Be(StatusArquivoEnviado.EmVerificacao);
        documento.Mensagem.Should().Be(MensagensDaVerificacaoDoArquivo.EmVerificacao);
        documento.EnviarParaVerificacao("outro").IsFailure.Should().BeTrue();
        documento.ETag.Should().Be(new string('a', 198));
    }

    [Fact]
    public void RegistrarVerificado_EmVerificacao_ConfirmaArquivo()
    {
        DocumentoAPublicar documento = EmVerificacao();
        DateTimeOffset instante = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        documento.RegistrarVerificado(123, new string('a', 64), instante, documento.ChaveDaCopiaGravada).Should().BeTrue();
        documento.Situacao.Should().Be(StatusArquivoEnviado.Confirmado);
        documento.TamanhoBytes.Should().Be(123);
        documento.HashSha256.Should().Be(new string('a', 64));
        documento.ConfirmadoEm.Should().Be(instante);
        documento.ObjectKeyConfirmado.Should().Be(documento.ChaveDaCopiaGravada);
        documento.Mensagem.Should().BeNull();
    }

    [Theory]
    [InlineData(MotivoDeRecusaDoArquivo.TamanhoExcedido)]
    [InlineData(MotivoDeRecusaDoArquivo.FormatoNaoCorresponde)]
    [InlineData(MotivoDeRecusaDoArquivo.PdfComSenha)]
    [InlineData(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca)]
    public void RegistrarRecusa_EmVerificacao_GravaMotivoEMensagem(MotivoDeRecusaDoArquivo motivo)
    {
        DocumentoAPublicar documento = EmVerificacao();
        documento.RegistrarRecusa(motivo).Should().BeTrue();
        documento.Situacao.Should().Be(StatusArquivoEnviado.Recusado);
        documento.MotivoDaRecusa.Should().Be(motivo);
        documento.Mensagem.Should().Be(MensagensDaVerificacaoDoArquivo.DaRecusa(motivo, documento.Formato.Codigo(), DocumentoAPublicar.TamanhoMaximoBytes));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void RegistrarRecusa_MotivoIndefinido_PreservaDocumento(int valor)
    {
        DocumentoAPublicar documento = EmVerificacao();
        documento.RegistrarRecusa((MotivoDeRecusaDoArquivo)valor).Should().BeFalse();
        documento.Situacao.Should().Be(StatusArquivoEnviado.EmVerificacao);
        documento.MotivoDaRecusa.Should().BeNull();
        documento.Mensagem.Should().Be(MensagensDaVerificacaoDoArquivo.EmVerificacao);
        documento.ETag.Should().Be("etag");
    }

    [Fact]
    public void RegistrarReenvioNecessario_EmVerificacao_EncerraArquivo()
    {
        DocumentoAPublicar documento = EmVerificacao();
        documento.RegistrarReenvioNecessario().Should().BeTrue();
        documento.Situacao.Should().Be(StatusArquivoEnviado.ReenvioNecessario);
        documento.Mensagem.Should().Be(MensagensDaVerificacaoDoArquivo.ReenvioNecessario);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RegistrarResultado_ForaDeVerificacao_IgnoraTodos(int situacao)
    {
        DocumentoAPublicar documento = Preparar(situacao);
        StatusArquivoEnviado anterior = documento.Situacao;
        documento.RegistrarVerificado(99, "novo", DateTimeOffset.UtcNow, "outra").Should().BeFalse();
        documento.RegistrarRecusa(MotivoDeRecusaDoArquivo.PdfComSenha).Should().BeFalse();
        documento.RegistrarReenvioNecessario().Should().BeFalse();
        documento.Situacao.Should().Be(anterior);
        if (situacao == 0) documento.Mensagem.Should().BeNull();
        else documento.EnviarParaVerificacao("novo").IsFailure.Should().BeTrue();
        documento.HashSha256.Should().Be(situacao == 1 ? new string('a', 64) : null);
        documento.MotivoDaRecusa.Should().Be(situacao == 2 ? MotivoDeRecusaDoArquivo.TamanhoExcedido : null);
    }

    private static DocumentoAPublicar Preparar(int situacao)
    {
        DocumentoAPublicar documento = Pendente();
        if (situacao == 0) return documento;
        documento.EnviarParaVerificacao("etag");
        if (situacao == 1) documento.RegistrarVerificado(10, new string('a', 64), DateTimeOffset.UnixEpoch, documento.ChaveDaCopiaGravada);
        if (situacao == 2) documento.RegistrarRecusa(MotivoDeRecusaDoArquivo.TamanhoExcedido);
        if (situacao == 3) documento.RegistrarReenvioNecessario();
        return documento;
    }

    private static DocumentoAPublicar EmVerificacao()
    {
        DocumentoAPublicar documento = Pendente();
        documento.EnviarParaVerificacao("etag");
        return documento;
    }

    private static DocumentoAPublicar Pendente() => DocumentoAPublicar.IniciarPendente(
        Guid.NewGuid(), FinalidadeDoDocumento.AnexoDoEdital, "documento", TiposDeMidiaDeArquivo.Pdf,
        TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
}
