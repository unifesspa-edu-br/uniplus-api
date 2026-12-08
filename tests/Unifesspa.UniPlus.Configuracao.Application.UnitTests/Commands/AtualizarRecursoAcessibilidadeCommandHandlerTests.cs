namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AtualizarRecursoAcessibilidadeCommandHandlerTests
{
    private readonly IRecursoAcessibilidadeRepository _repository = Substitute.For<IRecursoAcessibilidadeRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static RecursoAcessibilidade Existente(string nome = "Ledor") =>
        RecursoAcessibilidade.Criar("LEDOR", nome, null).Value!;

    private static AtualizarRecursoAcessibilidadeCommand Comando(Guid id, string nome = "Ledor", string codigo = "LEDOR") =>
        new(id, codigo, nome, "Descrição atualizada");

    [Fact]
    public async Task Handle_TodosOsCamposInvalidos_RetornaRecusasEmOrdem()
    {
        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            new AtualizarRecursoAcessibilidadeCommand(Guid.CreateVersion7(), "", "", new string('x', 2001)), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", RecursoAcessibilidadeErrorCodes.CodigoObrigatorio), ("nome", RecursoAcessibilidadeErrorCodes.NomeObrigatorio),
            ("descricao", RecursoAcessibilidadeErrorCodes.DescricaoTamanho), (null, RecursoAcessibilidadeErrorCodes.NaoEncontrado));
    }

    [Fact(DisplayName = "Recurso inexistente retorna NaoEncontrado (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrado()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((RecursoAcessibilidade?)null);

        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            Comando(id), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(RecursoAcessibilidadeErrorCodes.NaoEncontrado);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar para um código que colide com outro recurso vivo retorna conflito (409)")]
    public async Task Handle_CodigoColidente_RetornaConflito()
    {
        RecursoAcessibilidade existente = Existente("Ledor");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _repository.CodigoExisteEntreVivosAsync("TEMPO_ADICIONAL", existente.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            Comando(existente.Id, codigo: "TEMPO_ADICIONAL"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(RecursoAcessibilidadeErrorCodes.CodigoJaExiste);
        resultado.Errors.Single().Field.Should().Be("codigo");
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar para um nome que colide com outro recurso vivo retorna conflito (409)")]
    public async Task Handle_NomeColidente_RetornaConflito()
    {
        RecursoAcessibilidade existente = Existente("Ledor");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        // O novo nome "Tempo adicional" já pertence a outro recurso vivo.
        _repository.NomeExisteEntreVivosAsync("Tempo adicional", existente.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            Comando(existente.Id, nome: "Tempo adicional"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(RecursoAcessibilidadeErrorCodes.NomeJaExiste);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar para um nome distinto e livre é aceito e persiste")]
    public async Task Handle_NomeDistintoLivre_Aceita()
    {
        RecursoAcessibilidade existente = Existente("Ledor");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _repository.NomeExisteEntreVivosAsync("Prova ampliada", existente.Id, Arg.Any<CancellationToken>()).Returns(false);

        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            Comando(existente.Id, nome: "Prova ampliada"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        existente.Nome.Should().Be("Prova ampliada");
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Editar sem mudar código nem nome não consulta a unicidade")]
    public async Task Handle_NomeInalterado_NaoChecaUnicidade()
    {
        RecursoAcessibilidade existente = Existente("Ledor");
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            Comando(existente.Id, nome: "Ledor"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await _repository.DidNotReceive()
            .CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive()
            .NomeExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Campo inválido no payload propaga o erro buscando o recurso por Id — validação vence 404")]
    public async Task Handle_CampoInvalido_RetornaErroBuscandoPorId()
    {
        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            new AtualizarRecursoAcessibilidadeCommand(Guid.CreateVersion7(), "LEDOR", "A"), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(RecursoAcessibilidadeErrorCodes.NomeTamanho);
        await _repository.Received(1).ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Handle_CampoInvalidoECodigoENomeRepetidos_ReuneRecusasEmOrdem()
    {
        RecursoAcessibilidade recurso = Existente();
        _repository.ObterPorIdAsync(recurso.Id, Arg.Any<CancellationToken>()).Returns(recurso);
        _repository.CodigoExisteEntreVivosAsync("OUTRO", recurso.Id, Arg.Any<CancellationToken>()).Returns(true);
        _repository.NomeExisteEntreVivosAsync("Outro nome", recurso.Id, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            new AtualizarRecursoAcessibilidadeCommand(recurso.Id, "OUTRO", "Outro nome", new string('x', 1001)), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("descricao", RecursoAcessibilidadeErrorCodes.DescricaoTamanho), ("codigo", RecursoAcessibilidadeErrorCodes.CodigoJaExiste),
            ("nome", RecursoAcessibilidadeErrorCodes.NomeJaExiste));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CodigoENomeRepetidos_ReuneConflitosEmOrdem()
    {
        RecursoAcessibilidade recurso = Existente();
        _repository.ObterPorIdAsync(recurso.Id, Arg.Any<CancellationToken>()).Returns(recurso);
        _repository.CodigoExisteEntreVivosAsync("OUTRO", recurso.Id, Arg.Any<CancellationToken>()).Returns(true);
        _repository.NomeExisteEntreVivosAsync("Outro nome", recurso.Id, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            new AtualizarRecursoAcessibilidadeCommand(recurso.Id, "OUTRO", "Outro nome", "Descrição válida"), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("codigo", RecursoAcessibilidadeErrorCodes.CodigoJaExiste), ("nome", RecursoAcessibilidadeErrorCodes.NomeJaExiste));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ValoresRecusados_NaoConsultaEssesCampos()
    {
        RecursoAcessibilidade recurso = Existente();
        _repository.ObterPorIdAsync(recurso.Id, Arg.Any<CancellationToken>()).Returns(recurso);
        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            new(recurso.Id, "inválido", "", "Descrição válida"), _repository, _unitOfWork, CancellationToken.None);
        resultado.IsFailure.Should().BeTrue();
        await _repository.DidNotReceive().CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().NomeExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CodigoInalteradoENomeInvalido_NaoConsultaCodigo()
    {
        RecursoAcessibilidade recurso = Existente();
        _repository.ObterPorIdAsync(recurso.Id, Arg.Any<CancellationToken>()).Returns(recurso);
        Result resultado = await AtualizarRecursoAcessibilidadeCommandHandler.Handle(
            new(recurso.Id, recurso.Codigo.Valor, "", "Descrição válida"), _repository, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(("nome", RecursoAcessibilidadeErrorCodes.NomeObrigatorio));
        await _repository.DidNotReceive().CodigoExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

}
