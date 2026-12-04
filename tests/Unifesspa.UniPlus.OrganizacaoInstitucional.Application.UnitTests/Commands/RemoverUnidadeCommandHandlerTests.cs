namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Unidades;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RemoverUnidadeCommandHandlerTests
{
    private readonly CadastroDeUnidadeSimulado _cadastro = new();

    private Task<Result> RemoverAsync(Guid id) =>
        RemoverUnidadeCommandHandler.Handle(
            new RemoverUnidadeCommand(id), _cadastro.Conferencia, _cadastro.Gravacao, CancellationToken.None);

    [Fact(DisplayName = "Conferência recusada devolve a recusa sem remover nem tocar a unidade de trabalho")]
    public async Task ConferenciaRecusada_NaoRemove()
    {
        Result resultado = await RemoverAsync(Guid.NewGuid());

        resultado.Error!.Code.Should().Be(UnidadeErrorCodes.NaoEncontrada);
        _cadastro.Unidades.DidNotReceive().Remover(Arg.Any<Unidade>());
        _cadastro.UnitOfWork.ReceivedCalls().Should().BeEmpty();
        _cadastro.Cache.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Conferência aceita remove, salva, invalida o cache e devolve sucesso")]
    public async Task ConferenciaAceita_RemoveEInvalida()
    {
        Unidade unidade = _cadastro.UnidadeCadastrada();

        Result resultado = await RemoverAsync(unidade.Id);

        resultado.IsSuccess.Should().BeTrue();
        _cadastro.Unidades.Received(1).Remover(unidade);
        await _cadastro.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await _cadastro.Cache.Received(1).InvalidarAsync(Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Remover_TresImpedimentos_AcumulaRecusasEmOrdem()
    {
        Unidade unidade = _cadastro.UnidadeCadastrada();
        _cadastro.Unidades.PossuiSubordinadasVivasAsync(unidade.Id, Arg.Any<CancellationToken>()).Returns(true);
        _cadastro.Instituicoes.ExisteComUnidadeRaizAsync(unidade.Id, Arg.Any<CancellationToken>()).Returns(true);
        _cadastro.Processos.ListarAsync(CadastroCitadoPorProcesso.Unidade, unidade.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro(["ps-publicado"], 1, 1));
        Result resultado = await RemoverAsync(unidade.Id);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(UnidadeErrorCodes.RemocaoBloqueadaPorSubordinadas,
            UnidadeErrorCodes.RemocaoBloqueadaPorInstituicao, UnidadeErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Errors[^1].Error.Message.Should().Be("A unidade CEPS não pode ser excluída porque é citada por 2 processos seletivos: ps-publicado e mais 1 não publicado.");
        _cadastro.Unidades.DidNotReceive().Remover(Arg.Any<Unidade>());
        _cadastro.UnitOfWork.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Remover_UnidadeInexistente_NaoConsultaProcessos()
    {
        await RemoverAsync(Guid.NewGuid());
        await _cadastro.Processos.DidNotReceive().ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(),
            Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

}
