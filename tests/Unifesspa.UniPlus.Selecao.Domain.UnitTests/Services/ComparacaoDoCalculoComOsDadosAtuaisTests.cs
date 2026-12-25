namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

public sealed class ComparacaoDoCalculoComOsDadosAtuaisTests
{
    private static readonly string[] Coletados = ["DATA_NASCIMENTO", CenarioDasEntradasDaClassificacao.Fator];
    private static readonly DateTimeOffset Encerradas = CenarioDasEntradasDaClassificacao.Envio.AddDays(31);
    private readonly CenarioDasEntradasDaClassificacao _cenario = new();

    [Theory(DisplayName = "A retificação, e depois dela a mudança na forma de calcular, bastam para o cálculo estar desatualizado, sem ler inscrições")]
    [InlineData(true, 1, MotivoDaDesatualizacaoDoCalculo.EditalRetificado)]
    [InlineData(false, 1, MotivoDaDesatualizacaoDoCalculo.FormaDeCalcularAlterada)]
    [InlineData(true, 0, MotivoDaDesatualizacaoDoCalculo.EditalRetificado)]
    public async Task CompararAsync_SemConferirAsInscricoes(bool retificado, int versoesAdiante, MotivoDaDesatualizacaoDoCalculo esperado)
    {
        Guid lida = _cenario.Publicar(Coletados);
        if (retificado) _cenario.Publicar(Coletados);

        CalculoComparado comparado = await _cenario.CompararAntesDasNotasAsync(lida, VersaoDoCalculoDaClassificacao.Atual + versoesAdiante, Encerradas);

        comparado.Should().Be(new CalculoComparado(esperado, null));
        await _cenario.Participantes.DidNotReceive().LerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Quando um novo pedido seria recusado, o cálculo está desatualizado, e as causas são as da recusa")]
    public async Task CompararAsync_ComImpedimento_TrazAsCausas()
    {
        _cenario.RemanejaAntesDaSegundaOpcao = true;
        Guid lida = _cenario.Publicar(Coletados);

        CalculoComparado comparado = await _cenario.CompararAntesDasNotasAsync(lida, VersaoDoCalculoDaClassificacao.Atual, Encerradas);

        comparado.Motivo.Should().Be(MotivoDaDesatualizacaoDoCalculo.DadosComPendencia);
        comparado.Causas!.Select(static causa => causa.Code).Should().Equal(
            CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao, CalculoDaClassificacaoErrorCodes.RegraSemCalculo,
            CalculoDaClassificacaoErrorCodes.ImportacaoDasNotasNaoConfirmada);
    }
}
