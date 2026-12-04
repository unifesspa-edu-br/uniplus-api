namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class RemoverModalidadeCommandHandlerTests
{
    private readonly IModalidadeRepository _repository = Substitute.For<IModalidadeRepository>();
    private readonly IProcessosQueCitamCadastroReader _reader = Substitute.For<IProcessosQueCitamCadastroReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public RemoverModalidadeCommandHandlerTests() =>
        _reader.ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro([], 0, 0));

    private const string CodigoInstitucional = "PSVR_AMPLA";

    private static Modalidade Modalidade(string codigo = CodigoInstitucional) =>
        Domain.Entities.Modalidade.Criar(codigo, new Domain.Entities.DeclaracaoDaModalidade(
            ModalidadesDeTeste.Nome, null, "AMPLA", "RESTANTE_DAS_VAGAS_OFERTADAS", null, null, null, null, null,
            Regras.ValueObjects.PredicadoDnf.CriarDeCondicoesAgrupadas([]).Value!, null, null))
            .Value!;

    [Fact(DisplayName = "Modalidade referenciada por outra viva bloqueia a remoção (409)")]
    public async Task Handle_Referenciada_RetornaConflito()
    {
        Modalidade modalidade = Modalidade();
        _repository.ObterPorIdAsync(modalidade.Id, Arg.Any<CancellationToken>()).Returns(modalidade);
        _repository.EhReferenciadaPorOutraModalidadeVivaAsync(CodigoInstitucional, modalidade.Id, Arg.Any<CancellationToken>())
            .Returns(true);

        Result resultado = await RemoverModalidadeCommandHandler.Handle(
            new RemoverModalidadeCommand(modalidade.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.RemocaoBloqueadaPorReferencia);
        _repository.DidNotReceive().Remover(Arg.Any<Modalidade>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Modalidade livre de referências faz soft-delete (Remover + Salvar)")]
    public async Task Handle_Livre_FazSoftDelete()
    {
        Modalidade modalidade = Modalidade();
        _repository.ObterPorIdAsync(modalidade.Id, Arg.Any<CancellationToken>()).Returns(modalidade);
        _repository.EhReferenciadaPorOutraModalidadeVivaAsync(CodigoInstitucional, modalidade.Id, Arg.Any<CancellationToken>())
            .Returns(false);

        Result resultado = await RemoverModalidadeCommandHandler.Handle(
            new RemoverModalidadeCommand(modalidade.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(modalidade);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Modalidade do catálogo legal fixo bloqueia a remoção (409)")]
    [InlineData("LB_PPI")]
    [InlineData("AC")]
    [InlineData("AC_PCD")]
    [InlineData("AC_I")]
    [InlineData("AC_Q")]
    public async Task Handle_LegalFixa_RetornaConflito(string codigo)
    {
        Modalidade modalidade = Modalidade(codigo);
        _repository.ObterPorIdAsync(modalidade.Id, Arg.Any<CancellationToken>()).Returns(modalidade);

        Result resultado = await RemoverModalidadeCommandHandler.Handle(
            new RemoverModalidadeCommand(modalidade.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.RemocaoBloqueadaCodigoProtegido);
        await _repository.Received(1).EhReferenciadaPorOutraModalidadeVivaAsync(
            codigo, modalidade.Id, Arg.Any<CancellationToken>());
        _repository.DidNotReceive().Remover(Arg.Any<Modalidade>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Modalidade inexistente retorna NaoEncontrada (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrada()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((Modalidade?)null);

        Result resultado = await RemoverModalidadeCommandHandler.Handle(
            new RemoverModalidadeCommand(id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.NaoEncontrada);
        _repository.DidNotReceive().Remover(Arg.Any<Modalidade>());
        await _reader.DidNotReceive().ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CitadaPorProcesso_RecusaSemRemover()
    {
        Modalidade modalidade = Modalidade();
        _repository.ObterPorIdAsync(modalidade.Id, Arg.Any<CancellationToken>()).Returns(modalidade);
        _reader.ListarAsync(CadastroCitadoPorProcesso.Modalidade, modalidade.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro(["ps-a"], 1, 1));
        Result resultado = await RemoverModalidadeCommandHandler.Handle(new(modalidade.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Error.Message.Should().Be("A modalidade PSVR_AMPLA não pode ser excluída porque é citada por 2 processos seletivos: ps-a e mais 1 não publicado.");
        _repository.DidNotReceive().Remover(Arg.Any<Modalidade>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_TresImpedimentos_AcumulaRecusasEmOrdem()
    {
        Modalidade modalidade = Modalidade("AC");
        _repository.ObterPorIdAsync(modalidade.Id, Arg.Any<CancellationToken>()).Returns(modalidade);
        _repository.EhReferenciadaPorOutraModalidadeVivaAsync("AC", modalidade.Id, Arg.Any<CancellationToken>()).Returns(true);
        _reader.ListarAsync(CadastroCitadoPorProcesso.Modalidade, modalidade.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro(["ps-a"], 1, 0));
        Result resultado = await RemoverModalidadeCommandHandler.Handle(new(modalidade.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Error.Code, e.Error.Message)).Should().Equal(
            (ModalidadeErrorCodes.RemocaoBloqueadaCodigoProtegido, "Esta modalidade pertence ao catálogo legal fixo e não pode ser removida."),
            (ModalidadeErrorCodes.RemocaoBloqueadaPorReferencia, "Não é possível remover uma modalidade referenciada por outra modalidade viva (como origem de composição, destino, par ou modalidade final do remanejamento)."),
            (ModalidadeErrorCodes.RemocaoBloqueadaPorProcessoSeletivo, "A modalidade AC não pode ser excluída porque é citada por 1 processo seletivo: ps-a."));
        _repository.DidNotReceive().Remover(Arg.Any<Modalidade>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
