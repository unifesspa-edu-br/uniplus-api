namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Campi;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CorridaDaSiglaDoCampusTests
{
    private static readonly DateTimeOffset CarimboDaCidade = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly TimeProvider Relogio = new RelogioFixo();

    private readonly ICampusRepository _repository = Substitute.For<ICampusRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static DbUpdateException ViolacaoDe(string restricao) =>
        new("violação sintética de teste", new PostgresException("violação sintética de teste", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: restricao));

    private static Campus CampusExistente() =>
        Campus.Criar(
            "CAMar", "Campus Marabá", "1504208", "Marabá", "PA",
            ReferenciaCidadeGeo.OrigemGeoApi, CarimboDaCidade, null, null).Value!;

    private Task<Result<Guid>> Criar() =>
        CriarCampusCommandHandler.Handle(
            new CriarCampusCommand("CAMar", "Campus Marabá", "1504208", "Marabá", "PA", null, null),
            _repository, _unitOfWork, Relogio, CancellationToken.None);

    private async Task<Result> Atualizar()
    {
        Campus campus = CampusExistente();
        _repository.ObterPorIdAsync(campus.Id, Arg.Any<CancellationToken>()).Returns(campus);

        return await AtualizarCampusCommandHandler.Handle(
            new AtualizarCampusCommand(campus.Id, "CABel", "Campus Belém", "1504208", "Marabá", "PA", null, null),
            _repository, _unitOfWork, Relogio, CancellationToken.None);
    }

    [Fact(DisplayName = "Criação: corrida pelo índice da sigla vira recusa de sigla já existente no campo sigla e descarta o que não foi salvo")]
    public async Task Criar_CorridaPeloIndiceDaSigla_RecusaNoCampoSiglaEDescarta()
    {
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(ViolacaoDe(RestricoesDoBanco.CampusSiglaAtivos));

        Result<Guid> resultado = await Criar();

        resultado.Errors.Select(e => (e.Field, e.Error.Code))
            .Should().Equal(("sigla", CampusErrorCodes.SiglaJaExiste));
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Criação: violação de outro índice propaga sem descartar")]
    public async Task Criar_CorridaPorOutroIndice_PropagaSemDescartar()
    {
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(ViolacaoDe("ix_outro"));

        Func<Task> acao = Criar;

        await acao.Should().ThrowAsync<DbUpdateException>();
        _unitOfWork.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Atualização: corrida pelo índice da sigla vira recusa de sigla já existente no campo sigla e descarta o que não foi salvo")]
    public async Task Atualizar_CorridaPeloIndiceDaSigla_RecusaNoCampoSiglaEDescarta()
    {
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(ViolacaoDe(RestricoesDoBanco.CampusSiglaAtivos));

        Result resultado = await Atualizar();

        resultado.Errors.Select(e => (e.Field, e.Error.Code))
            .Should().Equal(("sigla", CampusErrorCodes.SiglaJaExiste));
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Atualização: violação de outro índice propaga sem descartar")]
    public async Task Atualizar_CorridaPorOutroIndice_PropagaSemDescartar()
    {
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(ViolacaoDe("ix_outro"));

        Func<Task> acao = Atualizar;

        await acao.Should().ThrowAsync<DbUpdateException>();
        _unitOfWork.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Criação: sigla já existente na consulta prévia sai igual à da corrida, no campo sigla")]
    public async Task Criar_SiglaJaExisteNaConsulta_RecusaNoCampoSigla()
    {
        _repository.SiglaExisteEntreLivosAsync("CAMAR", null, Arg.Any<CancellationToken>()).Returns(true);

        Result<Guid> resultado = await Criar();

        resultado.Errors.Select(e => (e.Field, e.Error.Code))
            .Should().Equal(("sigla", CampusErrorCodes.SiglaJaExiste));
        resultado.Errors[0].Error.Message.Should().NotContain("CAMAR");
    }

    [Fact(DisplayName = "Atualização: sigla já existente na consulta prévia sai igual à da corrida, no campo sigla")]
    public async Task Atualizar_SiglaJaExisteNaConsulta_RecusaNoCampoSigla()
    {
        _repository.SiglaExisteEntreLivosAsync("CABEL", Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(true);

        Result resultado = await Atualizar();

        resultado.Errors.Select(e => (e.Field, e.Error.Code))
            .Should().Equal(("sigla", CampusErrorCodes.SiglaJaExiste));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => CarimboDaCidade;
    }
}
