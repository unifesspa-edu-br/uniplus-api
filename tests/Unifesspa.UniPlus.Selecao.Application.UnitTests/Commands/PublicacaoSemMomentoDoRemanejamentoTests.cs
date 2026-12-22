namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PublicacaoSemMomentoDoRemanejamentoTests
{
    [Fact]
    public async Task Publicar_SemMomentoDoRemanejamento_AcumulaAsDemaisRecusas()
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(OperacaoQueCongela.Publicar)
            .Com(DefeitoDoCongelamento.Motivos);
        cenario.Processo.DefinirPreenchimentoDasVagas(
            RegrasDoPreenchimentoDeTeste.Ampla(RegrasDoPreenchimentoDeTeste.Ocupacao, RegrasDoPreenchimentoDeTeste.Quadro) with { Momento = null })
            .IsSuccess.Should().BeTrue();
        (Result resposta, IEnumerable<object> eventos) = await cenario.ExecutarAsync();
        ConferirRecusas(resposta);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
        cenario.AfirmarQueNaoTransitou();
    }

    private static void ConferirRecusas(Result resposta) =>
        resposta.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("/preenchimentoDasVagas/regraDoMomentoDoRemanejamento", PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria),
            ("/formularios", CenarioDeRecusaNoCongelamento.CausasDo(DefeitoDoCongelamento.Motivos)[0]),
            ("/taxaDeInscricao/fundamentos", CenarioDeRecusaNoCongelamento.CausasDo(DefeitoDoCongelamento.Motivos)[1]));
}
