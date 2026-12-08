namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ReferenciasReservaDemografica;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AtualizarReferenciaReservaDemograficaCommandHandlerTests
{
    private const string BaseLegal = "Lei 12.711/2012, art. 10, III";

    private readonly IReferenciaReservaDemograficaRepository _repository =
        Substitute.For<IReferenciaReservaDemograficaRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static ReferenciaReservaDemografica Existente() =>
        ReferenciaReservaDemografica.Criar("2022", 78.50m, 1.20m, 8.40m, BaseLegal).ValorEsperado();

    [Fact(DisplayName = "Referência inexistente retorna NaoEncontrada")]
    public async Task Handle_NaoEncontrada_RetornaErro()
    {
        Guid id = Guid.NewGuid();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>())
            .Returns((ReferenciaReservaDemografica?)null);

        Result resultado = await AtualizarReferenciaReservaDemograficaCommandHandler.Handle(
            new AtualizarReferenciaReservaDemograficaCommand(id, "2022", 79m, 1.3m, 8.5m, BaseLegal),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error?.Code.Should().Be(ReferenciaReservaDemograficaErrorCodes.NaoEncontrada);
    }

    [Fact(DisplayName = "Edição válida persiste e mantém sucesso")]
    public async Task Handle_DadosValidos_Persiste()
    {
        ReferenciaReservaDemografica existente = Existente();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        Result resultado = await AtualizarReferenciaReservaDemograficaCommandHandler.Handle(
            new AtualizarReferenciaReservaDemograficaCommand(existente.Id, "2022", 79m, 1.3m, 8.5m, BaseLegal),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        existente.PpiPercentual.Valor.Should().Be(79m);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Novo Censo já usado por outra referência viva retorna conflito")]
    public async Task Handle_CensoDuplicado_RetornaConflito()
    {
        ReferenciaReservaDemografica existente = Existente();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _repository.CensoExisteEntreLivosAsync("2010", existente.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result resultado = await AtualizarReferenciaReservaDemograficaCommandHandler.Handle(
            new AtualizarReferenciaReservaDemograficaCommand(existente.Id, "2010", 79m, 1.3m, 8.5m, BaseLegal),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error?.Code.Should().Be(ReferenciaReservaDemograficaErrorCodes.CensoJaExiste);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Percentual inválido e referência inexistente são recusados juntos")]
    public async Task Handle_CampoInvalidoEReferenciaInexistente_AcumulaRecusas()
    {
        Result resultado = await AtualizarReferenciaReservaDemograficaCommandHandler.Handle(
            new AtualizarReferenciaReservaDemograficaCommand(Guid.CreateVersion7(), "2022", 120m, 1.3m, 8.5m, BaseLegal),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error?.Code.Should().Be(ReferenciaReservaDemograficaErrorCodes.PercentualForaDeFaixa);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("ppiPercentual", ReferenciaReservaDemograficaErrorCodes.PercentualForaDeFaixa), (null, ReferenciaReservaDemograficaErrorCodes.NaoEncontrada));
        await _repository.Received(1).ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Corrida no índice do Censo na gravação da edição retorna CensoJaExiste")]
    public async Task Handle_CorridaNoIndiceDoCenso_RetornaConflito()
    {
        ReferenciaReservaDemografica existente = Existente();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateException(
                "violação sintética de teste",
                new PostgresException("violação sintética de teste", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: RestricoesDoBanco.ReferenciaDemograficaCensoAtivos)));

        Result resultado = await AtualizarReferenciaReservaDemograficaCommandHandler.Handle(
            new AtualizarReferenciaReservaDemograficaCommand(existente.Id, "2022", 79m, 1.3m, 8.5m, BaseLegal),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.Error?.Code.Should().Be(ReferenciaReservaDemograficaErrorCodes.CensoJaExiste);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Theory(DisplayName = "Percentual ausente é recusado e preserva o valor existente")]
    [InlineData("ppiPercentual")]
    [InlineData("quilombolaPercentual")]
    [InlineData("pcdPercentual")]
    public async Task Handle_PercentualAusente_RecusaComoObrigatorioSemGravar(string campo)
    {
        ReferenciaReservaDemografica existente = Existente();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        Result resultado = await AtualizarReferenciaReservaDemograficaCommandHandler.Handle(
            SemOPercentual(existente.Id, campo), _repository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Should().ContainSingle(e => e.Field == campo && e.Error.Code == CodigosDeValidacao.Obrigatorio);
        await _repository.Received(1).ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        existente.PpiPercentual.Valor.Should().Be(78.50m);
    }

    private static AtualizarReferenciaReservaDemograficaCommand SemOPercentual(Guid id, string campo)
    {
        AtualizarReferenciaReservaDemograficaCommand completo = new(id, "2022", 79m, 1.3m, 8.5m, BaseLegal);

        return campo switch
        {
            "ppiPercentual" => completo with { PpiPercentual = null },
            "quilombolaPercentual" => completo with { QuilombolaPercentual = null },
            _ => completo with { PcdPercentual = null },
        };
    }

    [Fact]
    public async Task Handle_TodosOsCamposInvalidosEReferenciaInexistente_RetornaTodasAsRecusas()
    {
        Result resultado = await AtualizarReferenciaReservaDemograficaCommandHandler.Handle(
            new(Guid.CreateVersion7(), "", 101m, 102m, 103m, ""), _repository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("censoReferencia", ReferenciaReservaDemograficaErrorCodes.CensoObrigatorio),
            ("ppiPercentual", ReferenciaReservaDemograficaErrorCodes.PercentualForaDeFaixa),
            ("quilombolaPercentual", ReferenciaReservaDemograficaErrorCodes.PercentualForaDeFaixa),
            ("pcdPercentual", ReferenciaReservaDemograficaErrorCodes.PercentualForaDeFaixa),
            ("baseLegal", ReferenciaReservaDemograficaErrorCodes.BaseLegalObrigatoria),
            (null, ReferenciaReservaDemograficaErrorCodes.NaoEncontrada));
    }

    [Fact]
    public async Task Handle_PercentualInvalidoECensoRepetido_RetornaAmbasAsRecusas()
    {
        ReferenciaReservaDemografica existente = Existente();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _repository.CensoExisteEntreLivosAsync("2010", existente.Id, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await AtualizarReferenciaReservaDemograficaCommandHandler.Handle(
            new(existente.Id, "2010", 101m, 1m, 1m, BaseLegal), _repository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("ppiPercentual", ReferenciaReservaDemograficaErrorCodes.PercentualForaDeFaixa),
            ("censoReferencia", ReferenciaReservaDemograficaErrorCodes.CensoJaExiste));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

}
