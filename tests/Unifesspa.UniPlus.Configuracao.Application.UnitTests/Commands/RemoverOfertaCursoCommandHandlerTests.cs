namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class RemoverOfertaCursoCommandHandlerTests
{
    private readonly IOfertaCursoRepository _repository = Substitute.For<IOfertaCursoRepository>();
    private readonly IProcessosQueCitamCadastroReader _reader = Substitute.For<IProcessosQueCitamCadastroReader>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static OfertaCurso NovaOferta()
    {
        UnidadeOfertante unidade = UnidadeOfertante.Criar(
            Guid.CreateVersion7(), "FACET", "Faculdade de Computação e Engenharia Elétrica", "Faculdade").Value!;

        return OfertaCurso.Criar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), unidade,
            new DeclaracaoDaOfertaDeCurso("OFERTA_REMOVIVEL", "REGULAR", null, "EXTENSIVO", "REGULAR", ["MATUTINO"])).Value!;
    }

    [Fact(DisplayName = "Oferta inexistente retorna NaoEncontrada (404)")]
    public async Task Handle_Inexistente_RetornaNaoEncontrada()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterParaRemocaoAsync(id, Arg.Any<CancellationToken>()).Returns((OfertaCurso?)null);

        Result resultado = await RemoverOfertaCursoCommandHandler.Handle(
            new RemoverOfertaCursoCommand(id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(OfertaCursoErrorCodes.NaoEncontrada);
        _repository.DidNotReceive().Remover(Arg.Any<OfertaCurso>());
        await _reader.DidNotReceive().ListarAsync(CadastroCitadoPorProcesso.OfertaDeCurso, Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Oferta sem citação é removida")]
    public async Task Handle_Existente_RemoveSemBloqueio()
    {
        OfertaCurso oferta = NovaOferta();
        _repository.ObterParaRemocaoAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        _reader.ListarAsync(CadastroCitadoPorProcesso.OfertaDeCurso, oferta.Id, 5, Arg.Any<CancellationToken>()).Returns(new ProcessosQueCitamCadastro([], 0, 0));

        Result resultado = await RemoverOfertaCursoCommandHandler.Handle(
            new RemoverOfertaCursoCommand(oferta.Id), _repository, _reader, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        _repository.Received(1).Remover(oferta);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
    [Theory]
    [InlineData(1, 0, "1 processo seletivo: ps-a.")]
    [InlineData(2, 0, "2 processos seletivos: ps-a, ps-b.")]
    [InlineData(7, 0, "7 processos seletivos: ps-a, ps-b, ps-c, ps-d, ps-e e mais 2.")]
    [InlineData(2, 1, "3 processos seletivos: ps-a, ps-b e mais 1 não publicado.")]
    [InlineData(0, 1, "1 processo seletivo não publicado.")]
    public async Task Handle_Citada_RecusaSemRemover(int total, int naoPublicados, string trecho)
    {
        OfertaCurso oferta = NovaOferta();
        string[] identificadores = [.. new[] { "ps-a", "ps-b", "ps-c", "ps-d", "ps-e" }.Take(total)];
        _repository.ObterParaRemocaoAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);
        _reader.ListarAsync(CadastroCitadoPorProcesso.OfertaDeCurso, oferta.Id, 5, Arg.Any<CancellationToken>()).Returns(new ProcessosQueCitamCadastro(identificadores, total, naoPublicados));
        Result resultado = await RemoverOfertaCursoCommandHandler.Handle(new(oferta.Id), _repository, _reader, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(OfertaCursoErrorCodes.RemocaoBloqueadaPorProcessoSeletivo);
        resultado.Error.Message.Should().Be($"A oferta de curso {oferta.Codigo} não pode ser excluída porque é citada por {trecho}");
        _repository.DidNotReceive().Remover(Arg.Any<OfertaCurso>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
