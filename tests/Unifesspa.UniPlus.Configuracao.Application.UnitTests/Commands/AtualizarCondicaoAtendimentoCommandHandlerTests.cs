namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CondicoesAtendimento;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AtualizarCondicaoAtendimentoCommandHandlerTests
{
    private readonly ICondicaoAtendimentoRepository _repository = Substitute.For<ICondicaoAtendimentoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static CondicaoAtendimentoEspecializado Existente(string codigo = "LACTANTE") =>
        CondicaoAtendimentoEspecializado.Criar(codigo, "Lactante", null).Value!;

    private static AtualizarCondicaoAtendimentoCommand Comando(Guid id, string codigo = "LACTANTE") =>
        new(id, codigo, "Lactante", "Atendimento ampliado");

    [Fact]
    public async Task Handle_TodosOsCamposInvalidos_RetornaRecusasEmOrdem()
    {
        Result resultado = await AtualizarCondicaoAtendimentoCommandHandler.Handle(
            new AtualizarCondicaoAtendimentoCommand(Guid.CreateVersion7(), "", "", new string('x', 2001)), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", CondicaoAtendimentoErrorCodes.CodigoObrigatorio), ("nome", CondicaoAtendimentoErrorCodes.NomeObrigatorio),
            ("descricao", CondicaoAtendimentoErrorCodes.DescricaoTamanho), (null, CondicaoAtendimentoErrorCodes.NaoEncontrada));
    }

    [Fact(DisplayName = "Condição inexistente retorna NaoEncontrada (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrada()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((CondicaoAtendimentoEspecializado?)null);

        Result resultado = await AtualizarCondicaoAtendimentoCommandHandler.Handle(
            Comando(id), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CondicaoAtendimentoErrorCodes.NaoEncontrada);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar para um código que colide com outra condição viva retorna conflito (409)")]
    public async Task Handle_CodigoColidente_RetornaConflito()
    {
        CondicaoAtendimentoEspecializado existente = Existente("LACTANTE");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _repository.CodigoExisteEntreVivosAsync("DISLEXIA", existente.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result resultado = await AtualizarCondicaoAtendimentoCommandHandler.Handle(
            Comando(existente.Id, codigo: "DISLEXIA"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CondicaoAtendimentoErrorCodes.CodigoJaExiste);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar para um código distinto e livre é aceito e persiste")]
    public async Task Handle_CodigoDistintoLivre_Aceita()
    {
        CondicaoAtendimentoEspecializado existente = Existente("LACTANTE");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _repository.CodigoExisteEntreVivosAsync("DISLEXIA", existente.Id, Arg.Any<CancellationToken>()).Returns(false);

        Result resultado = await AtualizarCondicaoAtendimentoCommandHandler.Handle(
            Comando(existente.Id, codigo: "DISLEXIA"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        existente.Codigo.Valor.Should().Be("DISLEXIA");
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar sem mudar o código não consulta a unicidade")]
    public async Task Handle_CodigoInalterado_NaoChecaUnicidade()
    {
        CondicaoAtendimentoEspecializado existente = Existente("LACTANTE");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        Result resultado = await AtualizarCondicaoAtendimentoCommandHandler.Handle(
            Comando(existente.Id, codigo: "LACTANTE"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await _repository.DidNotReceive()
            .CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Renomear o código reservado PCD é bloqueado (CodigoProtegidoNaoEditavel) consultando unicidade sem persistir")]
    public async Task Handle_RenomearPcd_BloqueiaConsultandoUnicidadeSemPersistir()
    {
        CondicaoAtendimentoEspecializado pcd = Existente(CodigoCondicao.Pcd);
        _repository.ObterPorIdAsync(pcd.Id, Arg.Any<CancellationToken>()).Returns(pcd);

        Result resultado = await AtualizarCondicaoAtendimentoCommandHandler.Handle(
            new AtualizarCondicaoAtendimentoCommand(pcd.Id, "LACTANTE", "Lactante", null),
            _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(CondicaoAtendimentoErrorCodes.CodigoProtegidoNaoEditavel);
        resultado.Errors.Single().Field.Should().Be("codigo");
        await _repository.Received(1)
            .CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Pedido inválido e cadastro inexistente retornam todas as recusas")]
    public async Task Handle_PayloadInvalidoEIdInexistente_RetornaRecusasEAviso()
    {
        Guid id = Guid.CreateVersion7();
        var comando = new AtualizarCondicaoAtendimentoCommand(id, "", "", null);

        Result resultado = await AtualizarCondicaoAtendimentoCommandHandler.Handle(
            comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", CondicaoAtendimentoErrorCodes.CodigoObrigatorio),
            ("nome", CondicaoAtendimentoErrorCodes.NomeObrigatorio),
            (null, CondicaoAtendimentoErrorCodes.NaoEncontrada));
        await _repository.Received(1).ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Handle_PcdComNomeVazioECodigoRepetido_ReuneRecusasEmOrdem()
    {
        CondicaoAtendimentoEspecializado pcd = Existente(CodigoCondicao.Pcd);
        _repository.ObterPorIdAsync(pcd.Id, Arg.Any<CancellationToken>()).Returns(pcd);
        _repository.CodigoExisteEntreVivosAsync("LACTANTE", pcd.Id, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await AtualizarCondicaoAtendimentoCommandHandler.Handle(
            new(pcd.Id, "LACTANTE", "", new string('x', 2001)), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", CondicaoAtendimentoErrorCodes.NomeObrigatorio),
            ("descricao", CondicaoAtendimentoErrorCodes.DescricaoTamanho),
            ("codigo", CondicaoAtendimentoErrorCodes.CodigoProtegidoNaoEditavel),
            ("codigo", CondicaoAtendimentoErrorCodes.CodigoJaExiste));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PcdECodigoRepetido_ReuneAsDuasRecusas()
    {
        CondicaoAtendimentoEspecializado pcd = Existente(CodigoCondicao.Pcd);
        _repository.ObterPorIdAsync(pcd.Id, Arg.Any<CancellationToken>()).Returns(pcd);
        _repository.CodigoExisteEntreVivosAsync("LACTANTE", pcd.Id, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await AtualizarCondicaoAtendimentoCommandHandler.Handle(
            new(pcd.Id, "LACTANTE", "Nome válido", null), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", CondicaoAtendimentoErrorCodes.CodigoProtegidoNaoEditavel),
            ("codigo", CondicaoAtendimentoErrorCodes.CodigoJaExiste));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("inválido")]
    [InlineData("LACTANTE")]
    public async Task Handle_CodigoRecusadoOuInalteradoENomeVazio_NaoConsultaCodigo(string codigo)
    {
        CondicaoAtendimentoEspecializado condicao = Existente();
        _repository.ObterPorIdAsync(condicao.Id, Arg.Any<CancellationToken>()).Returns(condicao);
        Result resultado = await AtualizarCondicaoAtendimentoCommandHandler.Handle(
            new(condicao.Id, codigo, "", null), _repository, _unitOfWork, CancellationToken.None);
        resultado.IsFailure.Should().BeTrue();
        await _repository.DidNotReceive().CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

}
