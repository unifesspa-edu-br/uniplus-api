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

public sealed class AlterarModeloDeDocumentoCommandHandlerTests
{
    private readonly IModeloDeDocumentoRepository _repository = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly Guid _tipo = Guid.NewGuid();

    [Fact]
    public async Task Handle_ModeloExistente_AlteraEGrava()
    {
        ModeloDeDocumento modelo = Preparar();
        _repository.TipoDeDocumentoExisteAsync(_tipo, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await Executar(new(modelo.Id, "Novo", "Descrição", _tipo));
        resultado.IsSuccess.Should().BeTrue();
        modelo.Nome.Should().Be("Novo");
        modelo.Descricao.Should().Be("Descrição");
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ModeloInexistente_RetornaNaoEncontrado()
    {
        _repository.TipoDeDocumentoExisteAsync(_tipo, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await Executar(new(Guid.NewGuid(), "Nome", null, _tipo));
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Handle_InexistenteEPedidoInvalido_AcumulaRecusas()
    {
        Result resultado = await Executar(new(Guid.NewGuid(), null, new string('x', 1001), Guid.NewGuid()));
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", ModeloDeDocumentoDoCadastroErrorCodes.NomeObrigatorio),
            ("descricao", ModeloDeDocumentoDoCadastroErrorCodes.DescricaoTamanho),
            ("tipoDeDocumentoId", ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoInexistente),
            (null, ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Handle_TipoInexistente_NaoAltera()
    {
        ModeloDeDocumento modelo = Preparar();
        Result resultado = await Executar(new(modelo.Id, "Novo", null, Guid.NewGuid()));
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoInexistente);
        modelo.Nome.Should().Be("Modelo");
        _unitOfWork.DidNotReceive().DescartarAlteracoesNaoSalvas();
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DeclaracaoInvalida_PropagaRecusasAcumuladas()
    {
        ModeloDeDocumento modelo = Preparar();
        Result resultado = await Executar(new(modelo.Id, null, new string('x', 1001), null));
        resultado.Errors.Select(e => e.Error.Code).Should().BeEquivalentTo(
            ModeloDeDocumentoDoCadastroErrorCodes.NomeObrigatorio, ModeloDeDocumentoDoCadastroErrorCodes.DescricaoTamanho,
            ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoObrigatorio);
    }

    [Fact]
    public async Task Handle_ModeloAtivoEDeclaracaoInvalida_PropagaTodasAsRecusas()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", TimeProvider.System, TimeSpan.FromMinutes(1)).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 1, new string('a', 64), TimeProvider.System.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        modelo.Ativar(TimeProvider.System);
        Guid tipo = Guid.NewGuid();
        Result resultado = await Executar(new(modelo.Id, null, new string('x', 1001), tipo));
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", ModeloDeDocumentoDoCadastroErrorCodes.NomeObrigatorio),
            ("descricao", ModeloDeDocumentoDoCadastroErrorCodes.DescricaoTamanho),
            ("tipoDeDocumentoId", ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoInexistente),
            ("tipoDeDocumentoId", ModeloDeDocumentoDoCadastroErrorCodes.TipoDeModeloAtivoNaoMuda));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private ModeloDeDocumento Preparar()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, _tipo)).Value!;
        _repository.ObterPorIdAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        return modelo;
    }

    private Task<Result> Executar(AlterarModeloDeDocumentoCommand command) =>
        AlterarModeloDeDocumentoCommandHandler.Handle(command, _repository, _unitOfWork, CancellationToken.None);
}
