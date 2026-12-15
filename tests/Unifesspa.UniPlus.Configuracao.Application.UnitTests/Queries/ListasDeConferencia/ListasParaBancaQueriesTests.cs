namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries.ListasDeConferencia;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ListasDeConferencia;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ListasParaBancaQueriesTests
{
    private readonly IListaDeConferenciaRepository _repositorio = Substitute.For<IListaDeConferenciaRepository>();

    [Fact]
    public async Task Listar_Sempre_SolicitaApenasAtivas()
    {
        ListarListasDeConferenciaAtivasQuery query = new(null, null, 10, default);
        _repositorio.ListarPaginadoAsync(null, null, 10, query.Direction, true, CancellationToken.None)
            .Returns(((IReadOnlyList<ListaDeConferencia>)Array.Empty<ListaDeConferencia>(), null, null));
        await ListarListasDeConferenciaAtivasQueryHandler.Handle(query, _repositorio, CancellationToken.None);
        await _repositorio.Received(1).ListarPaginadoAsync(null, null, 10, Arg.Any<PaginationDirection>(), true, CancellationToken.None);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Obter_ListaExistente_RespeitaSituacao(bool ativa)
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar("LISTA", "Lista", null, []).Value ?? throw new InvalidOperationException();
        if (!ativa) lista.Desativar();
        Guid id = Guid.NewGuid();
        _repositorio.ObterPorIdParaLeituraAsync(id, Arg.Any<CancellationToken>()).Returns(lista);
        Result<ListaDeConferenciaDto> resultado = await ObterListaDeConferenciaAtivaQueryHandler.Handle(new(id), _repositorio, CancellationToken.None);
        resultado.IsSuccess.Should().Be(ativa);
        if (!ativa) (resultado.Error ?? throw new InvalidOperationException()).Code.Should().Be(ListaDeConferenciaErrorCodes.NaoEncontrada);
    }

    [Fact]
    public async Task Obter_ListaInexistente_DevolveNaoEncontrada()
    {
        Result<ListaDeConferenciaDto> resultado = await ObterListaDeConferenciaAtivaQueryHandler.Handle(new(Guid.NewGuid()), _repositorio, CancellationToken.None);
        (resultado.Error ?? throw new InvalidOperationException()).Code.Should().Be(ListaDeConferenciaErrorCodes.NaoEncontrada);
    }
}
