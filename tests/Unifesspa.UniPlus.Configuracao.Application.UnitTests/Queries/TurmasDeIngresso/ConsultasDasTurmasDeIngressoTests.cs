namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries.TurmasDeIngresso;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ConsultasDasTurmasDeIngressoTests
{
    private readonly IOfertaCursoRepository _repository = Substitute.For<IOfertaCursoRepository>();

    private OfertaCurso OfertaViva()
    {
        OfertaCurso oferta = OfertaComTurmasDeTeste.Oferta(60);
        _repository.ObterPorIdParaLeituraAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        return oferta;
    }

    [Fact(DisplayName = "Listar devolve as turmas da oferta com os seis campos e a oferta de origem")]
    public async Task Listar_DevolveAsTurmas()
    {
        OfertaCurso oferta = OfertaViva();
        TurmaDeIngresso turma = OfertaComTurmasDeTeste.Cadastrada(oferta, OfertaComTurmasDeTeste.Dados());
        _repository.ListarTurmasDeIngressoAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns([turma]);

        Result<IReadOnlyList<TurmaDeIngressoDto>> resultado = await ListarTurmasDeIngressoQueryHandler.Handle(
            new ListarTurmasDeIngressoQuery(oferta.Id), _repository, CancellationToken.None);

        resultado.Value!.Should().ContainSingle().Which.Should().BeEquivalentTo(DtoEsperado(turma.Id, oferta.Id));
    }

    private static object DtoEsperado(Guid turmaId, Guid ofertaId) => new
    {
        Id = turmaId,
        OfertaCursoId = ofertaId,
        Numero = 1,
        Nome = "Entrada do 1º semestre",
        AnoDeIngresso = 2027,
        PeriodoDeIngresso = 2,
        TotalDeVagas = 15,
        IdentificadorDoCurriculoNoSistemaAcademico = OfertaComTurmasDeTeste.Curriculo,
    };

    [Fact(DisplayName = "Listar oferta sem turmas devolve lista vazia, não erro")]
    public async Task Listar_SemTurmas_ListaVazia()
    {
        OfertaCurso oferta = OfertaViva();
        _repository.ListarTurmasDeIngressoAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns([]);

        Result<IReadOnlyList<TurmaDeIngressoDto>> resultado = await ListarTurmasDeIngressoQueryHandler.Handle(
            new ListarTurmasDeIngressoQuery(oferta.Id), _repository, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeEmpty();
    }

    [Fact(DisplayName = "Listar oferta inexistente ou excluída: oferta não encontrada, sem listar turmas")]
    public async Task Listar_OfertaInexistente_NaoEncontrada()
    {
        Result<IReadOnlyList<TurmaDeIngressoDto>> resultado = await ListarTurmasDeIngressoQueryHandler.Handle(
            new ListarTurmasDeIngressoQuery(Guid.CreateVersion7()), _repository, CancellationToken.None);

        resultado.Error!.Code.Should().Be(OfertaCursoErrorCodes.NaoEncontrada);
        await _repository.DidNotReceive().ListarTurmasDeIngressoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Obter devolve a turma da oferta")]
    public async Task Obter_DevolveATurma()
    {
        OfertaCurso oferta = OfertaViva();
        TurmaDeIngresso turma = OfertaComTurmasDeTeste.Cadastrada(oferta, OfertaComTurmasDeTeste.Dados());
        _repository.ObterTurmaDeIngressoAsync(oferta.Id, turma.Id, Arg.Any<CancellationToken>()).Returns(turma);

        Result<TurmaDeIngressoDto> resultado = await ObterTurmaDeIngressoPorIdQueryHandler.Handle(
            new ObterTurmaDeIngressoPorIdQuery(oferta.Id, turma.Id), _repository, CancellationToken.None);

        resultado.Value!.Id.Should().Be(turma.Id);
        resultado.Value.OfertaCursoId.Should().Be(oferta.Id);
    }

    [Fact(DisplayName = "Obter turma que não é da oferta: turma de ingresso não encontrada")]
    public async Task Obter_TurmaDeOutraOferta_NaoEncontrada()
    {
        OfertaCurso oferta = OfertaViva();

        Result<TurmaDeIngressoDto> resultado = await ObterTurmaDeIngressoPorIdQueryHandler.Handle(
            new ObterTurmaDeIngressoPorIdQuery(oferta.Id, Guid.CreateVersion7()), _repository, CancellationToken.None);

        resultado.Error!.Code.Should().Be(TurmaDeIngressoErrorCodes.NaoEncontrada);
    }

    [Fact(DisplayName = "Obter com oferta inexistente: oferta não encontrada, antes de procurar a turma")]
    public async Task Obter_OfertaInexistente_OfertaNaoEncontrada()
    {
        Result<TurmaDeIngressoDto> resultado = await ObterTurmaDeIngressoPorIdQueryHandler.Handle(
            new ObterTurmaDeIngressoPorIdQuery(Guid.CreateVersion7(), Guid.CreateVersion7()), _repository, CancellationToken.None);

        resultado.Error!.Code.Should().Be(OfertaCursoErrorCodes.NaoEncontrada);
        await _repository.DidNotReceive().ObterTurmaDeIngressoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
