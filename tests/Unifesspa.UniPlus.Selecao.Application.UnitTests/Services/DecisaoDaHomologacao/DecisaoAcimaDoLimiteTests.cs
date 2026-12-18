namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class DecisaoAcimaDoLimiteTests
{
    [Fact]
    public async Task DecidirAsync_AcimaDoLimite_RecusaSemConferencias()
    {
        DecisaoDaHomologacaoDasInscricoes servico = new(null!, null!, null!);
        Guid[] ids = Enumerable.Range(0, PedidoDaDecisao.LimiteDeInscricoes + 1).Select(_ => Guid.NewGuid()).ToArray();
        PedidoDaDecisao pedido = PedidoDaDecisao.De("invalido", Guid.Empty, ids, null);
        Result<ReciboDasDecisoesDto> resultado = await servico.DecidirAsync(pedido, null!, Guid.Empty, DateTimeOffset.UtcNow, default);
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().Equal(pedido.RecusasDaDeclaracao());
        resultado.Errors.Select(x => x.Error.Code).Should().Contain(ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite);
    }
}
