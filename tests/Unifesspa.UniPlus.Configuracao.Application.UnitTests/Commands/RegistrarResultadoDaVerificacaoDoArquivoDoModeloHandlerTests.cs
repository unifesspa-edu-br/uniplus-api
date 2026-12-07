namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class RegistrarResultadoDaVerificacaoDoArquivoDoModeloHandlerTests
{
    private readonly IModeloDeDocumentoRepository _repository = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly DateTimeOffset _agora = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_Verificado_ConfirmaArquivo()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = CriarArquivo();
        (await ExecutarAsync(Verificado(arquivo.Id))).Should().BeEmpty();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Confirmado);
        arquivo.TamanhoBytes.Should().Be(42);
        arquivo.HashSha256.Should().Be(new string('a', 64));
        arquivo.ConfirmadoEm.Should().Be(_agora);
        arquivo.ObjectKeyConfirmado.Should().Be(arquivo.ChaveDefinitivaPrevista);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Theory]
    [InlineData(MotivoDaRecusa.TamanhoExcedido, MotivoDeRecusaDoArquivo.TamanhoExcedido)]
    [InlineData(MotivoDaRecusa.FormatoNaoCorresponde, MotivoDeRecusaDoArquivo.FormatoNaoCorresponde)]
    [InlineData(MotivoDaRecusa.PdfComSenha, MotivoDeRecusaDoArquivo.PdfComSenha)]
    [InlineData(MotivoDaRecusa.NaoPassouNaVerificacaoDeSeguranca, MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca)]
    public async Task Handle_Recusado_RegistraMotivo(MotivoDaRecusa motivo, MotivoDeRecusaDoArquivo esperado)
    {
        (_, ArquivoDoModeloDeDocumento arquivo) = CriarArquivo();
        await ExecutarAsync(new(arquivo.Id, VeredictoDaVerificacao.Recusado, motivo, null, null, null));
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Recusado);
        arquivo.MotivoDaRecusa.Should().Be(esperado);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_ReenvioNecessario_EncerraArquivo()
    {
        (_, ArquivoDoModeloDeDocumento arquivo) = CriarArquivo();
        await ExecutarAsync(new(arquivo.Id, VeredictoDaVerificacao.ReenvioNecessario, MotivoDaRecusa.NaoSeAplica, null, null, null));
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.ReenvioNecessario);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_ResultadoRepetido_PreservaPrimeiroResultado()
    {
        (_, ArquivoDoModeloDeDocumento arquivo) = CriarArquivo();
        await ExecutarAsync(Verificado(arquivo.Id));
        await ExecutarAsync(new(arquivo.Id, VeredictoDaVerificacao.Recusado, MotivoDaRecusa.PdfComSenha, null, null, null));
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Confirmado);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_ArquivoInexistente_IgnoraResultado()
    {
        (await ExecutarAsync(Verificado(Guid.NewGuid()))).Should().BeEmpty();
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_ResultadoMalformado_Rejeita()
    {
        Guid id = Guid.NewGuid();
        ResultadoDaVerificacaoDeArquivo resultado = Verificado(id) with { TamanhoBytes = null };
        Func<Task> acao = async () => await ExecutarAsync(resultado);
        await acao.Should().ThrowAsync<ResultadoDaVerificacaoInvalidoException>();
        await _repository.DidNotReceive().ObterPorArquivoIdAsync(Arg.Any<Guid>(), default);
    }

    private (ModeloDeDocumento, ArquivoDoModeloDeDocumento) CriarArquivo()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", CatalogoDeProtecaoDeTeste.Relogio(), TimeSpan.Zero).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        _repository.ObterPorArquivoIdAsync(arquivo.Id, default).Returns(modelo);
        return (modelo, arquivo);
    }

    private Task<IEnumerable<object>> ExecutarAsync(ResultadoDaVerificacaoDeArquivo resultado)
    {
        TimeProvider clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_agora);
        return RegistrarResultadoDaVerificacaoDoArquivoDoModeloHandler.Handle(resultado, _repository, _unitOfWork, clock, NullLogger.Instance, default);
    }

    private static ResultadoDaVerificacaoDeArquivo Verificado(Guid id) =>
        new(id, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica, new string('a', 64), 42, FormatoDoArquivo.Pdf);
}
