namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class TurmasDeIngressoCommandHandlerTests
{
    private readonly IOfertaCursoRepository _repository = Substitute.For<IOfertaCursoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private static DeclaracaoDaTurmaDeIngresso Turma() => new(1, "Entrada", 2027, 2, 10, "curriculo");

    [Fact]
    public async Task Criar_OfertaAusenteECampoInvalido_AcumulaRecusas()
    {
        CriarTurmaDeIngressoCommand comando = new(Guid.NewGuid(), Turma() with { Numero = 100 });

        Result<Guid> resultado = await CriarTurmaDeIngressoCommandHandler.Handle(comando, _repository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo, OfertaCursoErrorCodes.NaoEncontrada);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Criar_OfertaExistente_AdicionaEPersisteTurma()
    {
        OfertaCurso oferta = CriarOferta();
        _repository.ObterParaMutacaoAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        Result<Guid> resultado = await CriarTurmaDeIngressoCommandHandler.Handle(new(oferta.Id, Turma()), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).AdicionarTurma(Arg.Is<TurmaDeIngresso>(t => t.Id == resultado.Value));
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Alterar_OfertaExistente_TrocaCamposEPersiste()
    {
        OfertaCurso oferta = CriarOferta();
        Guid id = oferta.IncluirTurma(Turma()).Value;
        _repository.ObterParaMutacaoAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        Result resultado = await AlterarTurmaDeIngressoCommandHandler.Handle(new(oferta.Id, id, Turma() with { Numero = 2 }), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        oferta.TurmasDeIngresso.Single().Numero.Should().Be(2);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Excluir_TurmaExistente_RemoveEPersiste()
    {
        OfertaCurso oferta = CriarOferta();
        Guid id = oferta.IncluirTurma(Turma()).Value;
        _repository.ObterParaMutacaoAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        Result resultado = await ExcluirTurmaDeIngressoCommandHandler.Handle(new(oferta.Id, id), _repository, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).ExcluirTurma(Arg.Is<TurmaDeIngresso>(t => t.Id == id));
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("ux_turmas_de_ingresso_oferta_ano_numero", TurmaDeIngressoErrorCodes.NumeroJaEmUso)]
    [InlineData("ux_turmas_de_ingresso_oferta_ano_periodo_nome", TurmaDeIngressoErrorCodes.NomeJaEmUso)]
    public async Task Criar_ViolacaoDeIndice_DescartaEDevolveRecusa(string indice, string codigo)
    {
        OfertaCurso oferta = CriarOferta();
        _repository.ObterParaMutacaoAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(ViolacaoDeIndice(indice));

        Result<Guid> resultado = await CriarTurmaDeIngressoCommandHandler.Handle(new(oferta.Id, Turma()), _repository, _unitOfWork, CancellationToken.None);

        resultado.Error!.Code.Should().Be(codigo);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Alterar_ViolacaoDeIndice_DescartaEDevolveRecusa()
    {
        OfertaCurso oferta = CriarOferta();
        Guid id = oferta.IncluirTurma(Turma()).Value;
        _repository.ObterParaMutacaoAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(ViolacaoDeIndice("ux_turmas_de_ingresso_oferta_ano_numero"));

        Result resultado = await AlterarTurmaDeIngressoCommandHandler.Handle(new(oferta.Id, id, Turma()), _repository, _unitOfWork, CancellationToken.None);

        resultado.Error!.Code.Should().Be(TurmaDeIngressoErrorCodes.NumeroJaEmUso);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private static DbUpdateException ViolacaoDeIndice(string indice) => new("violação sintética",
        new PostgresException("violação sintética", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: indice));

    private static OfertaCurso CriarOferta()
    {
        UnidadeOfertante unidade = UnidadeOfertante.Criar(Guid.NewGuid(), "FACET", "Faculdade", "Faculdade").Value!;
        DeclaracaoDaOfertaDeCurso declaracao = new("TESTE", "REGULAR", null, "EXTENSIVO", "REGULAR", ["MATUTINO"], VagasAnuaisAutorizadas: 30);
        return OfertaCurso.Criar(Guid.NewGuid(), Guid.NewGuid(), unidade, declaracao).Value!;
    }
}
