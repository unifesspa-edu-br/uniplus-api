namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class RemoverRecursoAcessibilidadeCommandHandlerTests
{
    private readonly IRecursoAcessibilidadeRepository _repository = Substitute.For<IRecursoAcessibilidadeRepository>();
    private readonly IProcessosQueCitamCadastroReader _reader = Substitute.For<IProcessosQueCitamCadastroReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static RecursoAcessibilidade Recurso() =>
        RecursoAcessibilidade.Criar("LEDOR", "Ledor", null).Value!;

    [Fact(DisplayName = "Remover um recurso sem citação faz soft-delete")]
    public async Task Handle_RecursoExistente_FazSoftDelete()
    {
        RecursoAcessibilidade recurso = Recurso();
        _repository.ObterPorIdAsync(recurso.Id, Arg.Any<CancellationToken>()).Returns(recurso);

        _reader.ListarAsync(CadastroCitadoPorProcesso.RecursoDeAtendimento, recurso.Id, 5, Arg.Any<CancellationToken>()).Returns(new ProcessosQueCitamCadastro([], 0, 0));
        Result resultado = await RemoverRecursoAcessibilidadeCommandHandler.Handle(
            new RemoverRecursoAcessibilidadeCommand(recurso.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(recurso);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Remover um recurso inexistente retorna NaoEncontrado (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrado()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((RecursoAcessibilidade?)null);

        Result resultado = await RemoverRecursoAcessibilidadeCommandHandler.Handle(
            new RemoverRecursoAcessibilidadeCommand(id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(RecursoAcessibilidadeErrorCodes.NaoEncontrado);
        _repository.DidNotReceive().Remover(Arg.Any<RecursoAcessibilidade>());
        await _reader.DidNotReceive().ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }
    [Theory]
    [InlineData(1, 0, "1 processo seletivo: ps-a.")]
    [InlineData(2, 1, "3 processos seletivos: ps-a, ps-b e mais 1 não publicado.")]
    [InlineData(0, 1, "1 processo seletivo não publicado.")]
    public async Task Handle_Citado_RecusaSemRemover(int publicados, int naoPublicados, string relacao)
    {
        RecursoAcessibilidade recurso = Recurso();
        string[] nomes = [.. new[] { "ps-a", "ps-b" }.Take(publicados)];
        _repository.ObterPorIdAsync(recurso.Id, Arg.Any<CancellationToken>()).Returns(recurso);
        _reader.ListarAsync(CadastroCitadoPorProcesso.RecursoDeAtendimento, recurso.Id, 5, Arg.Any<CancellationToken>()).Returns(new ProcessosQueCitamCadastro(nomes, publicados, naoPublicados));
        Result resultado = await RemoverRecursoAcessibilidadeCommandHandler.Handle(new(recurso.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(RecursoAcessibilidadeErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Error.Message.Should().Be($"O recurso de atendimento {recurso.Codigo.Valor} não pode ser excluído porque é citado por {relacao}");
        _repository.DidNotReceive().Remover(Arg.Any<RecursoAcessibilidade>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
