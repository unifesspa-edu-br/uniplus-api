namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DecisaoIndividualDaFaltaDeEnvioEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A decisão individual da falta de envio exige sentido e grava o motivo do edital")]
    public async Task Decidir_FaltaDeEnvio_SemSentidoRecusaEComSentidoGravaMotivo()
    {
        await using CenarioDaFaltaDeEnvioPelaApi cenario = await CenarioDaFaltaDeEnvioPelaApi.CriarAsync(fixture);
        await LerAsync(cenario.EnviarAsync("assuncao", new { }), HttpStatusCode.Created);
        Guid proposta = (await LerAsync(cenario.EnviarAsync("propostas", new { }), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await ConferirRecusaAsync(cenario, proposta);

        await LerAsync(cenario.EnviarAsync("decisao", new { propostaId = proposta, justificativa = Justificativa, sentido = "DESFAVORAVEL" }),
            HttpStatusCode.Created);

        DecisaoDeRecurso? decisao = (await cenario.LerAsync()).Decisao;
        decisao.Should().NotBeNull();
        (decisao!.MotivoId, decisao.Sentido).Should().Be((cenario.MotivoId, SentidoDoMotivo.Desfavoravel));
    }

    private static async Task ConferirRecusaAsync(CenarioDaFaltaDeEnvioPelaApi cenario, Guid proposta)
    {
        JsonElement recusa = await LerAsync(cenario.EnviarAsync("decisao", new { propostaId = proposta, justificativa = Justificativa }),
            HttpStatusCode.UnprocessableEntity);
        Codigos(recusa).Should().Contain(JulgamentoDeRecursoErrorCodes.MotivoNaoInformado);
        (await cenario.LerAsync()).Decisao.Should().BeNull();
    }
}
