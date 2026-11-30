namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class ListarDadosCandidatoParaManutencaoQueryHandlerTests
{
    private readonly IDadoCandidatoRepository _repository = Substitute.For<IDadoCandidatoRepository>();

    public ListarDadosCandidatoParaManutencaoQueryHandlerTests()
    {
        _repository.ListarPaginadoAsync(default, default, default, default, default, default, default).ReturnsForAnyArgs(
            ((IReadOnlyList<DadoCandidato>)[], ((string SortKey, Guid Id)?)null, ((string SortKey, Guid Id)?)null));
    }

    [Theory]
    [InlineData("declarado")]
    [InlineData(" DECLARADO ")]
    [InlineData("   ")]
    [InlineData("DESCONHECIDO")]
    public async Task Handle_OrigemInvalida_RecusaSemConsultar(string origem)
    {
        Result<ListarDadosCandidatoParaManutencaoResult> resultado = await ListarAsync(origem);
        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.FiltroDeOrigemInvalida);
        resultado.Error.Message.Should().Be("Origem inválida. Use um dos códigos publicados para a origem do dado do candidato.");
        await _repository.DidNotReceiveWithAnyArgs().ListarPaginadoAsync(default, default, default, default, default, default, default);
    }

    [Theory]
    [InlineData("DECLARADO", OrigemDado.Declarado)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public async Task Handle_OrigemValida_ConsultaComFiltro(string? origem, OrigemDado? esperado)
    {
        Result<ListarDadosCandidatoParaManutencaoResult> resultado = await ListarAsync(origem);
        resultado.IsSuccess.Should().BeTrue();
        await _repository.Received(1).ListarPaginadoAsync(null, null, 20, PaginationDirection.Next, esperado, null, Arg.Any<CancellationToken>());
    }

    private Task<Result<ListarDadosCandidatoParaManutencaoResult>> ListarAsync(string? origem) =>
        ListarDadosCandidatoParaManutencaoQueryHandler.Handle(
            new ListarDadosCandidatoParaManutencaoQuery(null, null, 20, PaginationDirection.Next, origem, null), _repository, CancellationToken.None);
}
