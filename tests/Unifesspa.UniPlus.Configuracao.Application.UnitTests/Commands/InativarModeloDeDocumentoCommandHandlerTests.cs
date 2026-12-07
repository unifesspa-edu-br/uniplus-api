namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class InativarModeloDeDocumentoCommandHandlerTests
{
    private readonly IModeloDeDocumentoRepository _repository = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact]
    public async Task Handle_ModeloAtivo_InativaEGrava()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", TimeProvider.System, TimeSpan.FromMinutes(1)).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 1, new string('a', 64), TimeProvider.System.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        modelo.Ativar(TimeProvider.System);
        Result resultado = await Executar(modelo.Id);
        resultado.IsSuccess.Should().BeTrue();
        modelo.Situacao.Should().Be(SituacaoDoModeloDeDocumento.Inativo);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ModeloInativo_NaoGrava()
    {
        ModeloDeDocumento modelo = Preparar();
        Result resultado = await Executar(modelo.Id);
        resultado.IsSuccess.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ModeloInexistente_RetornaNaoEncontrado()
    {
        Result resultado = await Executar(Guid.NewGuid());
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
    }

    private ModeloDeDocumento Preparar()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        _repository.ObterPorIdAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        return modelo;
    }

    private Task<Result> Executar(Guid id) => InativarModeloDeDocumentoCommandHandler.Handle(new(id), _repository, _unitOfWork, CancellationToken.None);
}
