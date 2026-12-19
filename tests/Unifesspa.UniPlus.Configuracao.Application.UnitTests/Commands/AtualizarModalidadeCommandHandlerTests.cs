namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AtualizarModalidadeCommandHandlerTests
{
    private static readonly JsonSerializerOptions OpcoesJson = new(JsonSerializerDefaults.Web);
    private readonly IModalidadeRepository _repository = Substitute.For<IModalidadeRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private Modalidade Existente()
    {
        Modalidade modalidade = ModalidadesEntregues.PorCodigo("AC_PCD");
        _repository.ObterPorIdAsync(modalidade.Id, Arg.Any<CancellationToken>()).Returns(modalidade);
        return modalidade;
    }

    [Fact]
    public async Task Handle_PedidoValido_AlteraSomenteCamposEditaveis()
    {
        Modalidade modalidade = Existente();
        Guid id = modalidade.Id;
        Result resultado = await AtualizarModalidadeCommandHandler.Handle(new(id, "Novo nome", "Nova descrição", "Nova base"), _repository, _unitOfWork, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        modalidade.Nome.Should().Be("Novo nome");
        modalidade.Descricao.Should().Be("Nova descrição");
        modalidade.BaseLegal.Should().Be("Nova base");
        modalidade.Id.Should().Be(id);
        modalidade.Codigo.Valor.Should().Be("AC_PCD");
        modalidade.ComposicaoOrigem.Should().Be("AC");
        modalidade.RemanejamentoParametros.Destino.Should().Be("AC");
        modalidade.RegraDeAplicabilidade.MesmoConteudo(ModalidadesEntregues.PorCodigo("AC_PCD").RegraDeAplicabilidade).Should().BeTrue();
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CampoExtra_RecusaSemRepetirChave()
    {
        Modalidade modalidade = Existente();
        string nome = modalidade.Nome;
        Result resultado = await AtualizarModalidadeCommandHandler.Handle(new(modalidade.Id, "Nome novo") { OutrosCampos = new Dictionary<string, JsonElement> { ["campoDesconhecido"] = JsonSerializer.SerializeToElement("AC") } }, _repository, _unitOfWork, CancellationToken.None);
        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().BeNull();
        erro.Error.Code.Should().Be(ModalidadeErrorCodes.EstruturaProtegidaNaoEditavel);
        erro.Error.Message.Should().NotContain("campoDesconhecido", "a chave recebida não deve ser repetida");
        modalidade.Nome.Should().Be(nome);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ProprioNomeComEspacos_NaoConflita()
    {
        Modalidade modalidade = Existente();
        Result resultado = await AtualizarModalidadeCommandHandler.Handle(new(modalidade.Id, $"  {modalidade.Nome}  "), _repository, _unitOfWork, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        await _repository.DidNotReceive().NomeExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NomeJaExistente_RecusaSemGravar()
    {
        Modalidade modalidade = Existente();
        _repository.NomeExisteEntreVivosAsync("Outro nome", modalidade.Id, Arg.Any<CancellationToken>()).Returns(true);
        Result resultado = await AtualizarModalidadeCommandHandler.Handle(new(modalidade.Id, "  Outro nome  "), _repository, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.NomeJaExiste);
        resultado.Error.Message.Should().Be("Já existe uma modalidade ativa com o nome informado.");
        await _repository.Received(1).NomeExisteEntreVivosAsync("Outro nome", modalidade.Id, Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NomeLongo_NaoConsultaUnicidade()
    {
        Modalidade modalidade = Existente();
        Result resultado = await AtualizarModalidadeCommandHandler.Handle(new(modalidade.Id, new string('a', 201)), _repository, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.NomeTamanho);
        await _repository.DidNotReceive().NomeExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CorridaPorOutroIndice_Propaga()
    {
        Modalidade modalidade = Existente();
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateException(
            "violação sintética", new PostgresException("violação sintética", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: "ix_outro")));
        Func<Task> acao = () => AtualizarModalidadeCommandHandler.Handle(new(modalidade.Id, "Nome novo"), _repository, _unitOfWork, CancellationToken.None);
        await acao.Should().ThrowAsync<DbUpdateException>();
        _unitOfWork.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Handle_CorridaPeloIndiceDoNome_RetornaNomeJaExiste()
    {
        Modalidade modalidade = Existente();
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateException(
            "violação sintética", new PostgresException("violação sintética", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: RestricoesDoBanco.ModalidadeNomeAtivos)));
        Result resultado = await AtualizarModalidadeCommandHandler.Handle(new(modalidade.Id, "Nome novo"), _repository, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.NomeJaExiste);
        resultado.Error.Message.Should().Be("Já existe uma modalidade ativa com o nome informado.");
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public void Desserializar_CampoAdicional_PreencheOutrosCampos()
    {
        Guid id = Guid.NewGuid();
        string corpo = $$$"""{"id":"{{{id}}}","nome":"x","remanejamento":{"destino":"AC"}}""";
        AtualizarModalidadeCommand comando = JsonSerializer.Deserialize<AtualizarModalidadeCommand>(corpo, OpcoesJson)!;
        comando.OutrosCampos.Should().ContainKey("remanejamento");
        comando.OutrosCampos!["remanejamento"].GetProperty("destino").GetString().Should().Be("AC");
    }
}
