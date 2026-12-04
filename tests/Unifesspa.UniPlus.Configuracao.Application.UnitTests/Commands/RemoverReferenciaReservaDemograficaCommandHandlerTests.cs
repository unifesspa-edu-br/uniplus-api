namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ReferenciasReservaDemografica;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class RemoverReferenciaReservaDemograficaCommandHandlerTests
{
    private readonly IReferenciaReservaDemograficaRepository _repository = Substitute.For<IReferenciaReservaDemograficaRepository>();
    private readonly IProcessosQueCitamCadastroReader _reader = Substitute.For<IProcessosQueCitamCadastroReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact]
    public async Task Handle_Inexistente_RetornaNaoEncontradaSemConsultarCitacoes()
    {
        Guid id = Guid.NewGuid();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((ReferenciaReservaDemografica?)null);
        Result resultado = await RemoverReferenciaReservaDemograficaCommandHandler.Handle(new(id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ReferenciaReservaDemograficaErrorCodes.NaoEncontrada);
        await _reader.DidNotReceive().ListarAsync(Arg.Any<CadastroCitadoPorProcesso>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        _repository.DidNotReceive().Remover(Arg.Any<ReferenciaReservaDemografica>());
    }

    [Theory]
    [InlineData(2, 1, "3 processos seletivos: ps-a, ps-b e mais 1 não publicado")]
    [InlineData(0, 1, "1 processo seletivo não publicado")]
    public async Task Handle_Citada_RecusaSemRemover(int publicados, int naoPublicados, string relacao)
    {
        ReferenciaReservaDemografica referencia = NovaReferencia();
        _repository.ObterPorIdAsync(referencia.Id, Arg.Any<CancellationToken>()).Returns(referencia);
        _reader.ListarAsync(CadastroCitadoPorProcesso.ReferenciaDemografica, referencia.Id, 5, Arg.Any<CancellationToken>())
            .Returns(new ProcessosQueCitamCadastro([.. new[] { "ps-a", "ps-b" }.Take(publicados)], publicados, naoPublicados));
        Result resultado = await RemoverReferenciaReservaDemograficaCommandHandler.Handle(new(referencia.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ReferenciaReservaDemograficaErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Error.Message.Should().Be($"A referência demográfica 2022 não pode ser excluída porque é citada por {relacao}.");
        _repository.DidNotReceive().Remover(Arg.Any<ReferenciaReservaDemografica>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SemCitacao_RemoveReferencia()
    {
        ReferenciaReservaDemografica referencia = NovaReferencia();
        _repository.ObterPorIdAsync(referencia.Id, Arg.Any<CancellationToken>()).Returns(referencia);
        _reader.ListarAsync(CadastroCitadoPorProcesso.ReferenciaDemografica, referencia.Id, 5, Arg.Any<CancellationToken>()).Returns(new ProcessosQueCitamCadastro([], 0, 0));
        Result resultado = await RemoverReferenciaReservaDemograficaCommandHandler.Handle(new(referencia.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(referencia);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private static ReferenciaReservaDemografica NovaReferencia() =>
        ReferenciaReservaDemografica.Criar("2022", 78.50m, 1.20m, 8.40m, "Lei 12.711/2012").Value!;
}
