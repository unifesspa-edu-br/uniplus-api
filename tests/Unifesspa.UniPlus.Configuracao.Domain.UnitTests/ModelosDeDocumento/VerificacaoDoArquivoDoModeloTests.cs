namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ModelosDeDocumento;

using AwesomeAssertions;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

public sealed class VerificacaoDoArquivoDoModeloTests
{
    private static readonly DateTimeOffset Instante = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void EnviarParaVerificacao_ETagAusente_Recusa(string? etag)
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = Criar();
        modelo.EnviarParaVerificacao(arquivo, etag).Errors.Should().ContainSingle(e => e.Field == "etag");
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Pendente);
        arquivo.Mensagem.Should().BeNull();
    }

    [Fact]
    public void EnviarParaVerificacao_ETagLongoOuNuloNoMeio_Recusa()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = Criar();
        modelo.EnviarParaVerificacao(arquivo, new string('a', 201)).IsFailure.Should().BeTrue();
        modelo.EnviarParaVerificacao(arquivo, "a\0b").IsFailure.Should().BeTrue();
        modelo.EnviarParaVerificacao(arquivo, new string('a', 200)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void EnviarParaVerificacao_FormatoOcupado_RecusaOutrosEnvios()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento primeiro) = Criar();
        ArquivoDoModeloDeDocumento segundo = Iniciar(modelo);
        modelo.EnviarParaVerificacao(primeiro, " etag ").IsSuccess.Should().BeTrue();
        primeiro.ETag.Should().Be("etag");
        primeiro.Mensagem.Should().Be(MensagensDaVerificacaoDoArquivo.EmVerificacao);
        modelo.Ativar().IsFailure.Should().BeTrue();
        modelo.EnviarParaVerificacao(segundo, "etag").Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo);
        modelo.IniciarEnvio("PDF", "modelo", TimeProvider.System, TimeSpan.Zero).Error!.Message.Should().Be("Já existe arquivo neste formato confirmado ou em verificação.");
    }

    [Fact]
    public void RegistrarResultadoDaVerificacao_Aprovado_GravaDadosEIgnoraRepeticao()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = EmVerificacao();
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 123, new string('a', 64), Instante.AddTicks(9), arquivo.ChaveDaCopiaGravada).Should().BeTrue();
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, MotivoDeRecusaDoArquivo.PdfComSenha).Should().BeFalse();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Confirmado);
        arquivo.TamanhoBytes.Should().Be(123);
        arquivo.HashSha256.Should().Be(new string('a', 64));
        arquivo.ConfirmadoEm.Should().Be(Instante);
        arquivo.ObjectKeyConfirmado.Should().Be(arquivo.ChaveDaCopiaGravada);
        arquivo.Mensagem.Should().BeNull();
        modelo.Ativar().IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(MotivoDeRecusaDoArquivo.PdfComSenha)]
    [InlineData(MotivoDeRecusaDoArquivo.FormatoNaoCorresponde)]
    [InlineData(MotivoDeRecusaDoArquivo.TamanhoExcedido)]
    [InlineData(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca)]
    public void RegistrarResultadoDaVerificacao_Recusado_ExibeMotivoELiberaFormato(MotivoDeRecusaDoArquivo motivo)
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = EmVerificacao();
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, motivo).Should().BeTrue();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Recusado);
        arquivo.MotivoDaRecusa.Should().Be(motivo);
        arquivo.Mensagem.Should().Be(MensagensDaVerificacaoDoArquivo.DaRecusa(motivo, "PDF", ArquivoDoModeloDeDocumento.TamanhoMaximoBytes));
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id).Should().BeFalse();
        Iniciar(modelo).Situacao.Should().Be(SituacaoDoArquivoDoModelo.Pendente);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void RegistrarResultadoDaVerificacao_MotivoIndefinido_PreservaArquivo(int valor)
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = EmVerificacao();
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, (MotivoDeRecusaDoArquivo)valor).Should().BeFalse();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.EmVerificacao);
        arquivo.MotivoDaRecusa.Should().BeNull();
        arquivo.Mensagem.Should().Be(MensagensDaVerificacaoDoArquivo.EmVerificacao);
        arquivo.ETag.Should().Be("etag");
    }

    [Fact]
    public void RegistrarResultadoDaVerificacao_ReenvioNecessario_EncerraEIgnoraRepeticao()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = EmVerificacao();
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id).Should().BeTrue();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.ReenvioNecessario);
        arquivo.Mensagem.Should().Be(MensagensDaVerificacaoDoArquivo.ReenvioNecessario);
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 1, "hash", Instante, "chave").Should().BeFalse();
        Iniciar(modelo).Situacao.Should().Be(SituacaoDoArquivoDoModelo.Pendente);
    }

    [Fact]
    public void RegistrarResultadoDaVerificacao_PendenteOuDesconhecido_Ignora()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = Criar();
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id).Should().BeFalse();
        modelo.RegistrarResultadoDaVerificacao(Guid.NewGuid(), MotivoDeRecusaDoArquivo.PdfComSenha).Should().BeFalse();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Pendente);
    }

    private static (ModeloDeDocumento, ArquivoDoModeloDeDocumento) Criar()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        return (modelo, Iniciar(modelo));
    }

    private static (ModeloDeDocumento, ArquivoDoModeloDeDocumento) EmVerificacao()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = Criar();
        modelo.EnviarParaVerificacao(arquivo, "etag").IsSuccess.Should().BeTrue();
        return (modelo, arquivo);
    }

    private static ArquivoDoModeloDeDocumento Iniciar(ModeloDeDocumento modelo) =>
        modelo.IniciarEnvio("PDF", "modelo", TimeProvider.System, TimeSpan.Zero).Value!;
}
