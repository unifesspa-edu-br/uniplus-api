namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.Queries.TiposDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ListarTiposDocumentoQueryHandlerTests
{
    private readonly ITipoDocumentoRepository _repository = Substitute.For<ITipoDocumentoRepository>();

    [Fact]
    public async Task Handle_BuscaECategoriaInvalidas_AcumulaRecusasSemConsultarRepositorio()
    {
        Result<ListarTiposDocumentoResult> resultado = await ListarAsync(new string('x', 201), "inválida");
        resultado.Errors.Select(e => e.Field).Should().Equal("q", "categoria");
        await _repository.DidNotReceiveWithAnyArgs().ListarPaginadoAsync(default, default, default, default, default, default, default);
    }

    [Fact]
    public async Task Handle_CategoriaVazia_EnviaNulo()
    {
        _repository.ListarPaginadoAsync(default, default, default, default, default, default, default).ReturnsForAnyArgs(
            ((IReadOnlyList<TipoDocumento>)[], ((string, Guid)?)null, ((string, Guid)?)null));
        Result<ListarTiposDocumentoResult> resultado = await ListarAsync(null, "");
        resultado.IsSuccess.Should().BeTrue();
        await _repository.Received(1).ListarPaginadoAsync(null, null, null, null, 20, PaginationDirection.Next, CancellationToken.None);
    }

    private Task<Result<ListarTiposDocumentoResult>> ListarAsync(string? busca, string? categoria) =>
        ListarTiposDocumentoQueryHandler.Handle(new(busca, categoria, null, null, 20, PaginationDirection.Next), _repository, CancellationToken.None);
}
