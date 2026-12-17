namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.TurmasDeIngresso;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AlterarTurmaDeIngressoCommandHandlerTests
{
    private readonly IOfertaCursoRepository _repository = Substitute.For<IOfertaCursoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private Task<Result> Alterar(Guid ofertaId, Guid turmaId, DadosDaTurmaDeIngresso dados) =>
        AlterarTurmaDeIngressoCommandHandler.Handle(
            new AlterarTurmaDeIngressoCommand(ofertaId, turmaId, dados), _repository, _unitOfWork, CancellationToken.None);

    private (OfertaCurso Oferta, TurmaDeIngresso Turma) OfertaComUmaTurma()
    {
        OfertaCurso oferta = OfertaComTurmasDeTeste.Oferta(30);
        TurmaDeIngresso turma = OfertaComTurmasDeTeste.Cadastrada(oferta, OfertaComTurmasDeTeste.Dados(vagas: 15));
        _repository.ObterComTurmasParaAlterarAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        return (oferta, turma);
    }

    [Fact(DisplayName = "Alteração válida substitui os campos da turma e grava uma vez")]
    public async Task Handle_AlteracaoValida_SubstituiEGrava()
    {
        (OfertaCurso oferta, TurmaDeIngresso turma) = OfertaComUmaTurma();

        Result resultado = await Alterar(oferta.Id, turma.Id, OfertaComTurmasDeTeste.Dados(vagas: 30, nome: "Entrada de 2027"));

        resultado.IsSuccess.Should().BeTrue();
        turma.TotalDeVagas.Should().Be(30);
        turma.Nome.Should().Be("Entrada de 2027");
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A turma alterada não conta duas vezes na soma do ano")]
    public async Task Handle_PropriaTurmaNaoContaDuasVezes()
    {
        (OfertaCurso oferta, TurmaDeIngresso turma) = OfertaComUmaTurma();

        Result resultado = await Alterar(oferta.Id, turma.Id, OfertaComTurmasDeTeste.Dados(vagas: 30));

        resultado.IsSuccess.Should().BeTrue("as 15 vagas antigas saem da soma e as 30 novas entram");
    }

    [Fact(DisplayName = "Soma acima das vagas anuais é recusada no campo totalDeVagas e nada é gravado")]
    public async Task Handle_SomaAcimaDoLimite_Recusa()
    {
        (OfertaCurso oferta, TurmaDeIngresso turma) = OfertaComUmaTurma();

        Result resultado = await Alterar(oferta.Id, turma.Id, OfertaComTurmasDeTeste.Dados(vagas: 31));

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("totalDeVagas");
        resultado.Errors[0].Error.Code.Should().Be(TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Turma que não é da oferta: recusa de campo primeiro e turma não encontrada por último")]
    public async Task Handle_TurmaDeOutraOferta_NaoEncontradaPorUltimo()
    {
        (OfertaCurso oferta, _) = OfertaComUmaTurma();

        Result resultado = await Alterar(oferta.Id, Guid.CreateVersion7(), OfertaComTurmasDeTeste.Dados(numero: 2, nome: "Outra", periodo: 9));

        resultado.Errors.Select(static erro => erro.Field).Should().Equal("periodoDeIngresso", null);
        resultado.Errors[^1].Error.Code.Should().Be(TurmaDeIngressoErrorCodes.NaoEncontrada);
    }

    [Fact(DisplayName = "Oferta inexistente: recusas de campo primeiro e oferta não encontrada por último")]
    public async Task Handle_OfertaInexistente_OfertaPorUltimo()
    {
        _repository.ObterComTurmasParaAlterarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((OfertaCurso?)null);

        Result resultado = await Alterar(Guid.CreateVersion7(), Guid.CreateVersion7(), OfertaComTurmasDeTeste.Dados(numero: 0));

        resultado.Errors.Select(static erro => erro.Field).Should().Equal("numero", null);
        resultado.Errors[^1].Error.Code.Should().Be(OfertaCursoErrorCodes.NaoEncontrada);
    }

    [Fact(DisplayName = "Corrida no índice do número na alteração: vira conflito e o rastreamento é descartado")]
    public async Task Handle_ViolacaoDoIndice_ConflitoEDescarta()
    {
        (OfertaCurso oferta, TurmaDeIngresso turma) = OfertaComUmaTurma();
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateException(
            "violação sintética de teste",
            new PostgresException("violação sintética de teste", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: RestricoesDoBanco.TurmaDeIngressoNumeroNoAno)));

        Result resultado = await Alterar(oferta.Id, turma.Id, OfertaComTurmasDeTeste.Dados(numero: 2));

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("numero");
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }
}
