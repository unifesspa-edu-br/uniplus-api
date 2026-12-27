namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

public sealed class ConferenciaDoCalculoDaClassificacaoTests
{
    private readonly CenarioDasEntradasDaClassificacao _cenario = new();

    [Theory(DisplayName = "A correção de recurso por aplicar é a última causa, com a quantidade, mesmo sem conferir as inscrições")]
    [InlineData(0)]
    [InlineData(2)]
    public async Task ConferirAsync_CorrecoesPorAplicar_AcrescentaDepoisDasOutrasRecusas(int quantidade)
    {
        _cenario.CorrecoesPorAplicar = quantidade;
        _cenario.RemanejaAntesDaSegundaOpcao = true;
        _cenario.Publicar(["DATA_NASCIMENTO", CenarioDasEntradasDaClassificacao.Fator]);
        CalculoConferido conferido = await _cenario.ConferirAntesDasNotasAsync(Guid.CreateVersion7(), CenarioDasEntradasDaClassificacao.Envio.AddDays(30));
        conferido.Inscricoes.Should().BeNull();
        conferido.Impedimentos(Cursos(1, [new Linha("AC", 1)], CenarioDasEntradasDaClassificacao.CursoA)).Select(static erro => erro.Code).Should().Equal(
            [CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao, CalculoDaClassificacaoErrorCodes.RegraSemCalculo,
                NotasDoEnemErrorCodes.InscricoesEmAndamento, CalculoDaClassificacaoErrorCodes.ImportacaoDasNotasNaoConfirmada,
                .. quantidade > 0 ? [CalculoDaClassificacaoErrorCodes.CorrecaoDeRecursoPorAplicar] : Array.Empty<string>()]);
        if (quantidade > 0) conferido.CorrecaoDeRecursoPorAplicar!.Message.Should().Be(
            "Há decisões de recurso sobre nota que ainda não foram processadas: 2. A classificação só é calculada depois que todas forem processadas.");
        else conferido.CorrecaoDeRecursoPorAplicar.Should().BeNull();
        await _cenario.Correcoes.Received(1).ContarPorAplicarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
    }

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
