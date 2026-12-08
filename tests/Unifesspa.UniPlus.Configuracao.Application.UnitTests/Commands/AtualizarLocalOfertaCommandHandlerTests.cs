namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.LocaisOferta;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AtualizarLocalOfertaCommandHandlerTests
{
    private readonly ILocalOfertaRepository _repository = Substitute.For<ILocalOfertaRepository>();
    private readonly ICampusRepository _campusRepository = Substitute.For<ICampusRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static LocalOferta Existente() =>
        LocalOferta.Criar(
            new("POLO_DE_EDUCACAO_A_DISTANCIA", null, "1504208", "Marabá", "PA", null, null),
            TimeProvider.System.GetUtcNow()).ValorEsperado();

    private static AtualizarLocalOfertaCommand Comando(Guid id, Guid? campusId = null) =>
        new(id, "POLO_DE_EDUCACAO_A_DISTANCIA", "1504208", "Marabá", "PA", campusId, null, null);

    [Fact(DisplayName = "Local inexistente retorna NaoEncontrado (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrado()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((LocalOferta?)null);

        Result resultado = await AtualizarLocalOfertaCommandHandler.Handle(
            Comando(id), _repository, _campusRepository, _unitOfWork, TimeProvider.System, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(LocalOfertaErrorCodes.NaoEncontrado);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Atualização válida persiste")]
    public async Task Handle_Valido_Persiste()
    {
        LocalOferta existente = Existente();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        Result resultado = await AtualizarLocalOfertaCommandHandler.Handle(
            Comando(existente.Id), _repository, _campusRepository, _unitOfWork, TimeProvider.System, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Tipo inválido propaga o erro de domínio e inexistência sem persistir")]
    public async Task Handle_TipoInvalido_RetornaRecusasEAviso()
    {
        var comando = new AtualizarLocalOfertaCommand(
            Guid.CreateVersion7(), "INEXISTENTE", "1504208", "Marabá", "PA", null, null, null);

        Result resultado = await AtualizarLocalOfertaCommandHandler.Handle(
            comando, _repository, _campusRepository, _unitOfWork, TimeProvider.System, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("tipo", LocalOfertaErrorCodes.TipoInvalido), (null, LocalOfertaErrorCodes.NaoEncontrado));
        await _repository.Received(1).ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Tipo inválido e cidade ausente no mesmo payload acumulam as violações")]
    public async Task Handle_TipoInvalidoECidadeAusente_AcumulaAsViolacoes()
    {
        var comando = new AtualizarLocalOfertaCommand(
            Guid.CreateVersion7(), "INEXISTENTE", null, null, null, null, null, null);

        Result resultado = await AtualizarLocalOfertaCommandHandler.Handle(
            comando, _repository, _campusRepository, _unitOfWork, TimeProvider.System, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("tipo", LocalOfertaErrorCodes.TipoInvalido),
            ("cidadeCodigoIbge", Unifesspa.UniPlus.Kernel.Domain.Cidades.CidadeReferenciaErrorCodes.CodigoIbgeObrigatorio),
            ("cidadeNome", Unifesspa.UniPlus.Kernel.Domain.Cidades.CidadeReferenciaErrorCodes.NomeObrigatorio),
            ("cidadeUf", Unifesspa.UniPlus.Kernel.Domain.Cidades.CidadeReferenciaErrorCodes.UfObrigatoria),
            (null, LocalOfertaErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Handle_LocalInexistenteComCampusInformado_RetornaDeclaracaoEAviso()
    {
        var comando = new AtualizarLocalOfertaCommand(Guid.CreateVersion7(), "INEXISTENTE", null, null, null, Guid.CreateVersion7(), null, new string('X', 21));
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        Result resultado = await AtualizarLocalOfertaCommandHandler.Handle(
            comando, _repository, _campusRepository, _unitOfWork, relogio, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("tipo", LocalOfertaErrorCodes.TipoInvalido),
            ("cidadeCodigoIbge", CidadeReferenciaErrorCodes.CodigoIbgeObrigatorio),
            ("cidadeNome", CidadeReferenciaErrorCodes.NomeObrigatorio),
            ("cidadeUf", CidadeReferenciaErrorCodes.UfObrigatoria), ("codigoEmec", LocalOfertaErrorCodes.CodigoEmecTamanho),
            (null, LocalOfertaErrorCodes.NaoEncontrado));
        await _campusRepository.DidNotReceive().ExisteVivoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Campus responsável inexistente retorna erro sem persistir")]
    public async Task Handle_CampusResponsavelInexistente_RetornaErroSemPersistir()
    {
        LocalOferta existente = Existente();
        Guid campusId = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _campusRepository.ExisteVivoAsync(campusId, Arg.Any<CancellationToken>()).Returns(false);

        Result resultado = await AtualizarLocalOfertaCommandHandler.Handle(
            Comando(existente.Id, campusId), _repository, _campusRepository, _unitOfWork, TimeProvider.System, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(LocalOfertaErrorCodes.CampusResponsavelNaoEncontrado);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Campus responsável inalterado não consulta a existência de novo")]
    public async Task Handle_CampusResponsavelInalterado_NaoConsultaDeNovo()
    {
        Guid campusId = Guid.CreateVersion7();
        LocalOferta existente = LocalOferta.Criar(
            new("POLO_DE_EDUCACAO_A_DISTANCIA", campusId, "1504208", "Marabá", "PA", null, null),
            TimeProvider.System.GetUtcNow()).ValorEsperado();
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        Result resultado = await AtualizarLocalOfertaCommandHandler.Handle(
            Comando(existente.Id, campusId), _repository, _campusRepository, _unitOfWork, TimeProvider.System, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await _campusRepository.DidNotReceive().ExisteVivoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
