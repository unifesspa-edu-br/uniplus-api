namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries.TurmasDeIngresso;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ConsultasDeTurmasTests
{
    private readonly IOfertaCursoRepository _repository = Substitute.For<IOfertaCursoRepository>();

    [Fact]
    public async Task Listar_OfertaAusente_Recusa()
    {
        Result<IReadOnlyList<TurmaDeIngressoDto>> resultado = await ListarTurmasDeIngressoQueryHandler.Handle(new(Guid.NewGuid()), _repository, CancellationToken.None);

        resultado.Error!.Code.Should().Be(OfertaCursoErrorCodes.NaoEncontrada);
    }

    [Fact]
    public async Task Listar_OfertaExistente_OrdenaPorAnoENumero()
    {
        OfertaCurso oferta = CriarOferta();
        oferta.IncluirTurma(Turma(2, 2027));
        oferta.IncluirTurma(Turma(1, 2027));
        oferta.IncluirTurma(Turma(1, 2028));
        _repository.ObterComTurmasParaLeituraAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        Result<IReadOnlyList<TurmaDeIngressoDto>> resultado = await ListarTurmasDeIngressoQueryHandler.Handle(new(oferta.Id), _repository, CancellationToken.None);

        resultado.Value!.Select(t => (t.AnoDeIngresso, t.Numero)).Should().Equal((2027, 1), (2027, 2), (2028, 1));
    }

    [Fact]
    public async Task Obter_OfertaAusente_RecusaOferta()
    {
        Result<TurmaDeIngressoDto> resultado = await ObterTurmaDeIngressoQueryHandler.Handle(new(Guid.NewGuid(), Guid.NewGuid()), _repository, CancellationToken.None);

        resultado.Error!.Code.Should().Be(OfertaCursoErrorCodes.NaoEncontrada);
    }

    [Fact]
    public async Task Obter_TurmaAusente_RecusaTurma()
    {
        OfertaCurso oferta = CriarOferta();
        _repository.ObterComTurmasParaLeituraAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        Result<TurmaDeIngressoDto> resultado = await ObterTurmaDeIngressoQueryHandler.Handle(new(oferta.Id, Guid.NewGuid()), _repository, CancellationToken.None);

        resultado.Error!.Code.Should().Be(TurmaDeIngressoErrorCodes.NaoEncontrada);
    }

    [Fact]
    public async Task Obter_TurmaExistente_DevolveDados()
    {
        OfertaCurso oferta = CriarOferta();
        Guid turmaId = oferta.IncluirTurma(Turma(1, 2027)).Value;
        _repository.ObterComTurmasParaLeituraAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        Result<TurmaDeIngressoDto> resultado = await ObterTurmaDeIngressoQueryHandler.Handle(new(oferta.Id, turmaId), _repository, CancellationToken.None);

        resultado.Value!.Id.Should().Be(turmaId);
        resultado.Value.OfertaCursoId.Should().Be(oferta.Id);
    }

    private static OfertaCurso CriarOferta()
    {
        UnidadeOfertante unidade = UnidadeOfertante.Criar(Guid.NewGuid(), "FACET", "Faculdade", "Faculdade").Value!;
        DeclaracaoDaOfertaDeCurso declaracao = new("TESTE", "REGULAR", null, "EXTENSIVO", "REGULAR", ["MATUTINO"]);
        return OfertaCurso.Criar(Guid.NewGuid(), Guid.NewGuid(), unidade, declaracao).Value!;
    }

    private static DeclaracaoDaTurmaDeIngresso Turma(int numero, int ano) => new(numero, $"Turma {numero}", ano, 2, 10, "curriculo");
}
