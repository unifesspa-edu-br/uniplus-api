namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AtivarModeloDeDocumentoCommandHandlerTests
{
    private readonly IModeloDeDocumentoRepository _repository = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly Guid _tipo = Guid.NewGuid();

    [Fact]
    public async Task Handle_ModeloInexistente_RetornaNaoEncontrado()
    {
        (Result result, _) = await AtivarModeloDeDocumentoCommandHandler.Handle(new(Guid.NewGuid()), _repository, _unitOfWork, TimeProvider.System, CancellationToken.None);
        result.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Handle_SemArquivoConfirmado_RecusaAtivacao()
    {
        ModeloDeDocumento modelo = Criar();
        _repository.ObterPorIdAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        (Result result, IEnumerable<object> eventos) = await AtivarModeloDeDocumentoCommandHandler.Handle(new(modelo.Id), _repository, _unitOfWork, TimeProvider.System, CancellationToken.None);
        eventos.Should().BeEmpty();
        result.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.SemArquivoConfirmado);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ComAtivoAnterior_InativaAnteriorEGrava()
    {
        ModeloDeDocumento modelo = CriarComArquivo();
        ModeloDeDocumento anterior = CriarComArquivo();
        anterior.Ativar(TimeProvider.System);
        _repository.ObterPorIdAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        _repository.ObterAtivoDoTipoAsync(_tipo, Arg.Any<CancellationToken>()).Returns(anterior);
        (Result result, IEnumerable<object> eventos) = await AtivarModeloDeDocumentoCommandHandler.Handle(new(modelo.Id), _repository, _unitOfWork, TimeProvider.System, CancellationToken.None);
        eventos.Should().ContainSingle().Which.Should().BeOfType<CopiaDoArquivoDoModeloSolicitadaEvent>();
        result.IsSuccess.Should().BeTrue();
        modelo.Situacao.Should().Be(SituacaoDoModeloDeDocumento.Ativo);
        anterior.Situacao.Should().Be(SituacaoDoModeloDeDocumento.Inativo);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ModeloAtivo_NaoGrava()
    {
        ModeloDeDocumento modelo = CriarComArquivo();
        modelo.Ativar(TimeProvider.System);
        _repository.ObterPorIdAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        (Result result, _) = await AtivarModeloDeDocumentoCommandHandler.Handle(new(modelo.Id), _repository, _unitOfWork, TimeProvider.System, CancellationToken.None);
        result.IsSuccess.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ArquivoEmVerificacaoOuRecusado_RecusaAtivacao(bool recusado)
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", TimeProvider.System, TimeSpan.FromMinutes(1)).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        if (recusado) modelo.RegistrarResultadoDaVerificacao(arquivo.Id, MotivoDeRecusaDoArquivo.PdfComSenha);
        _repository.ObterPorIdAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        (Result resultado, _) = await AtivarModeloDeDocumentoCommandHandler.Handle(new(modelo.Id), _repository, _unitOfWork, TimeProvider.System, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.SemArquivoConfirmado);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private ModeloDeDocumento Criar() => ModeloDeDocumento.Cadastrar(new("Modelo", null, _tipo)).Value!;

    private ModeloDeDocumento CriarComArquivo()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", TimeProvider.System, TimeSpan.FromMinutes(1)).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 1, new string('a', 64), TimeProvider.System.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        return modelo;
    }
}
