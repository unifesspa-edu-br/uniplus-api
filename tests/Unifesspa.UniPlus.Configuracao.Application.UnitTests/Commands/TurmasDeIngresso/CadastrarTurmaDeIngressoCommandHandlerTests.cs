namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.TurmasDeIngresso;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CadastrarTurmaDeIngressoCommandHandlerTests
{
    private readonly IOfertaCursoRepository _repository = Substitute.For<IOfertaCursoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private Task<Result<Guid>> Cadastrar(Guid ofertaId, Application.DTOs.DadosDaTurmaDeIngresso dados) =>
        CadastrarTurmaDeIngressoCommandHandler.Handle(
            new CadastrarTurmaDeIngressoCommand(ofertaId, dados), _repository, _unitOfWork, CancellationToken.None);

    private OfertaCurso OfertaEncontrada(int? vagasAnuais = 30)
    {
        OfertaCurso oferta = OfertaComTurmasDeTeste.Oferta(vagasAnuais);
        _repository.ObterComTurmasParaAlterarAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        return oferta;
    }

    [Fact(DisplayName = "Turma válida é cadastrada, gravada uma vez e o identificador volta")]
    public async Task Handle_TurmaValida_GravaEDevolveOId()
    {
        OfertaCurso oferta = OfertaEncontrada();

        Result<Guid> resultado = await Cadastrar(oferta.Id, OfertaComTurmasDeTeste.Dados());

        resultado.IsSuccess.Should().BeTrue();
        oferta.TurmasDeIngresso.Should().ContainSingle().Which.Id.Should().Be(resultado.Value);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A oferta é carregada pela leitura com trava, nunca pela leitura simples")]
    public async Task Handle_CarregaAOfertaComTrava()
    {
        OfertaCurso oferta = OfertaEncontrada();

        await Cadastrar(oferta.Id, OfertaComTurmasDeTeste.Dados());

        await _repository.Received(1).ObterComTurmasParaAlterarAsync(oferta.Id, Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Oferta inexistente: as recusas de campo vêm primeiro e a oferta não encontrada vem por último")]
    public async Task Handle_OfertaInexistente_CamposPrimeiroOfertaPorUltimo()
    {
        _repository.ObterComTurmasParaAlterarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((OfertaCurso?)null);

        Result<Guid> resultado = await Cadastrar(Guid.CreateVersion7(), OfertaComTurmasDeTeste.Dados(numero: 100, periodo: 5));

        resultado.Errors.Select(static erro => erro.Field).Should().Equal("numero", "periodoDeIngresso", null);
        resultado.Errors[^1].Error.Code.Should().Be(OfertaCursoErrorCodes.NaoEncontrada);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Oferta inexistente com turma válida: só a oferta não encontrada, sem recusa de campo")]
    public async Task Handle_OfertaInexistenteTurmaValida_SoAOferta()
    {
        _repository.ObterComTurmasParaAlterarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((OfertaCurso?)null);

        Result<Guid> resultado = await Cadastrar(Guid.CreateVersion7(), OfertaComTurmasDeTeste.Dados());

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(OfertaCursoErrorCodes.NaoEncontrada);
    }

    [Fact(DisplayName = "Várias recusas voltam juntas, na ordem da tabela, e nada é gravado")]
    public async Task Handle_VariasRecusas_VoltamNaOrdemDaTabela()
    {
        OfertaCurso oferta = OfertaEncontrada(30);
        OfertaComTurmasDeTeste.Cadastrada(oferta, OfertaComTurmasDeTeste.Dados(numero: 1, nome: "Primeira", vagas: 15));

        Result<Guid> resultado = await Cadastrar(oferta.Id, OfertaComTurmasDeTeste.Dados(numero: 100, periodo: 5, vagas: 16));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("numero", TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo),
            ("periodoDeIngresso", TurmaDeIngressoErrorCodes.PeriodoDeIngressoForaDoCalendario),
            ("totalDeVagas", TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas));
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Corrida no índice do número: a violação vira conflito no campo numero e o rastreamento é descartado")]
    public async Task Handle_ViolacaoDoIndiceDoNumero_ConflitoNoNumero()
    {
        OfertaCurso oferta = OfertaEncontrada();
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Violacao(RestricoesDoBanco.TurmaDeIngressoNumeroNoAno));

        Result<Guid> resultado = await Cadastrar(oferta.Id, OfertaComTurmasDeTeste.Dados());

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("numero");
        resultado.Errors[0].Error.Code.Should().Be(TurmaDeIngressoErrorCodes.NumeroJaEmUsoNoAno);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Corrida no índice do nome: a violação vira conflito no campo nome e o rastreamento é descartado")]
    public async Task Handle_ViolacaoDoIndiceDoNome_ConflitoNoNome()
    {
        OfertaCurso oferta = OfertaEncontrada();
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Violacao(RestricoesDoBanco.TurmaDeIngressoNomeNoPeriodo));

        Result<Guid> resultado = await Cadastrar(oferta.Id, OfertaComTurmasDeTeste.Dados());

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("nome");
        resultado.Errors[0].Error.Code.Should().Be(TurmaDeIngressoErrorCodes.NomeJaEmUsoNoPeriodo);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Violação de outra restrição não é traduzida: a exceção propaga")]
    public async Task Handle_ViolacaoDeOutraRestricao_Propaga()
    {
        OfertaCurso oferta = OfertaEncontrada();
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Violacao("ux_outra_restricao"));

        Func<Task> acao = () => Cadastrar(oferta.Id, OfertaComTurmasDeTeste.Dados());

        await acao.Should().ThrowAsync<DbUpdateException>();
        _unitOfWork.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    private static DbUpdateException Violacao(string restricao) =>
        new("violação sintética de teste",
            new PostgresException("violação sintética de teste", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: restricao));
}
