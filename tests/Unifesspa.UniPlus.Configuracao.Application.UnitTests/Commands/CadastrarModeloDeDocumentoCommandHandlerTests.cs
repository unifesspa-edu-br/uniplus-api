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

public sealed class CadastrarModeloDeDocumentoCommandHandlerTests
{
    private readonly IModeloDeDocumentoRepository _repository = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly Guid _tipo = Guid.NewGuid();

    [Fact]
    public async Task Handle_DeclaracaoValida_CadastraInativoERetornaId()
    {
        _repository.TipoDeDocumentoExisteAsync(_tipo, Arg.Any<CancellationToken>()).Returns(true);
        Result<Guid> resultado = await Executar(new("Modelo", null, _tipo));
        resultado.IsSuccess.Should().BeTrue();
        await _repository.Received(1).AdicionarAsync(Arg.Is<ModeloDeDocumento>(m => m.Id == resultado.Value && m.Situacao == SituacaoDoModeloDeDocumento.Inativo), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_TipoInexistente_RecusaCadastro()
    {
        Result<Guid> resultado = await Executar(new("Modelo", null, _tipo));
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoInexistente);
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloDeDocumento>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DeclaracaoInvalida_PropagaRecusasAcumuladas()
    {
        Result<Guid> resultado = await Executar(new(null, new string('x', 1001), null));
        resultado.Errors.Select(e => e.Error.Code).Should().BeEquivalentTo(
            ModeloDeDocumentoDoCadastroErrorCodes.NomeObrigatorio, ModeloDeDocumentoDoCadastroErrorCodes.DescricaoTamanho,
            ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoObrigatorio);
        await _repository.DidNotReceive().TipoDeDocumentoExisteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private Task<Result<Guid>> Executar(CadastrarModeloDeDocumentoCommand command) =>
        CadastrarModeloDeDocumentoCommandHandler.Handle(command, _repository, _unitOfWork, CancellationToken.None);
}
