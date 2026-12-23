namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ConferenciaDoCalculoDaClassificacaoTests
{
    private readonly CenarioDasEntradasDaClassificacao _cenario = new();

    [Theory(DisplayName = "A configuração e o período de inscrição são recusados juntos, nesta ordem, sem ler nenhuma inscrição")]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public async Task ConferirAsync_ItemQueNaoServe_RecusaSemLerInscricoes(int diasDepoisDoInicio, bool inscricoesAbertas)
    {
        _cenario.RemanejaAntesDaSegundaOpcao = true;
        _cenario.Publicar(["DATA_NASCIMENTO", CenarioDasEntradasDaClassificacao.Fator]);

        CalculoConferido conferido = await _cenario.ConferirAntesDasNotasAsync(Guid.CreateVersion7(), CenarioDasEntradasDaClassificacao.Envio.AddDays(diasDepoisDoInicio));

        conferido.Inscricoes.Should().BeNull();
        conferido.Recusas.Select(static recusa => recusa.Code).Should().Equal(
        [
            CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao, CalculoDaClassificacaoErrorCodes.RegraSemCalculo,
            .. inscricoesAbertas ? [NotasDoEnemErrorCodes.InscricoesEmAndamento] : Array.Empty<string>(),
        ]);
        await _cenario.Participantes.DidNotReceive().LerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
