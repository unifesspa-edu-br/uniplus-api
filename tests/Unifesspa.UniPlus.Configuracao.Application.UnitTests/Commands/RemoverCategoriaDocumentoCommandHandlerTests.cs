namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CategoriasDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class RemoverCategoriaDocumentoCommandHandlerTests
{
    private readonly ICategoriaDocumentoRepository _repository = Substitute.For<ICategoriaDocumentoRepository>();
    private readonly IProcessosQueCitamCadastroReader _reader = Substitute.For<IProcessosQueCitamCadastroReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact(DisplayName = "Categoria existente é removida e a remoção é persistida")]
    public async Task Handle_Existente_RemoveEPersiste()
    {
        CategoriaDocumento categoria = CategoriaDocumento.Criar("OBSOLETA", "Obsoleta", null, 0).Value!;
        _repository.ObterPorIdAsync(categoria.Id, Arg.Any<CancellationToken>()).Returns(categoria);

        _reader.ListarAsync(CadastroCitadoPorProcesso.CategoriaDeDocumento, categoria.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro([], 0, 0));
        Result resultado = await RemoverCategoriaDocumentoCommandHandler.Handle(
            new RemoverCategoriaDocumentoCommand(categoria.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(categoria);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Id inexistente retorna NaoEncontrada sem remover nem persistir")]
    public async Task Handle_Inexistente_RetornaNaoEncontrada()
    {
        _repository.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((CategoriaDocumento?)null);

        Result resultado = await RemoverCategoriaDocumentoCommandHandler.Handle(
            new RemoverCategoriaDocumentoCommand(Guid.CreateVersion7()), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CategoriaDocumentoErrorCodes.NaoEncontrada);
        _repository.DidNotReceive().Remover(Arg.Any<CategoriaDocumento>());
        await _reader.DidNotReceive().ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
    [Theory]
    [InlineData(1, 0, "1 processo seletivo: ps-a.")]
    [InlineData(2, 1, "3 processos seletivos: ps-a, ps-b e mais 1 não publicado.")]
    [InlineData(0, 1, "1 processo seletivo não publicado.")]
    public async Task Handle_Citada_RecusaSemRemover(int publicados, int naoPublicados, string relacao)
    {
        CategoriaDocumento categoria = CategoriaDocumento.Criar("OBSOLETA", "Obsoleta", null, 0).Value!;
        string[] nomes = [.. new[] { "ps-a", "ps-b" }.Take(publicados)];
        _repository.ObterPorIdAsync(categoria.Id, Arg.Any<CancellationToken>()).Returns(categoria);
        _reader.ListarAsync(CadastroCitadoPorProcesso.CategoriaDeDocumento, categoria.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro(nomes, publicados, naoPublicados));
        Result resultado = await RemoverCategoriaDocumentoCommandHandler.Handle(new(categoria.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(CategoriaDocumentoErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Error.Message.Should().Be($"A categoria de documento {categoria.Codigo.Valor} não pode ser excluída porque é citada por {relacao}");
        _repository.DidNotReceive().Remover(Arg.Any<CategoriaDocumento>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
