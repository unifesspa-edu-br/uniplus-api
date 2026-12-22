namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class PreenchimentoHttpDeTeste
{
    internal static async Task DeclararAmplaAsync(HttpClient client, Guid processoId)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Put, $"/api/selecao/processos-seletivos/{processoId}/preenchimento-das-vagas")
        {
            Content = JsonContent.Create(CorpoAmpla()),
        };
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        ApoioDaPublicacaoDoProcessoSeletivo.AppendTestAuth(pedido);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }
    private static object CorpoAmpla() => new
    {
        regraDeOcupacao = new { codigo = RegraDeOcupacaoDasVagas.NaOrdemDeclarada.Codigo(), versao = "v1" },
        ordemDeOcupacao = new[] { "AC" },
        regraDoQuadroDeRemanejamento = new { codigo = RegraDoQuadroDeRemanejamento.DoCadastroDasModalidades.Codigo(), versao = "v1" },
        regraDoMomentoDoRemanejamento = new { codigo = RegraDoMomentoDoRemanejamento.NaHora.Codigo(), versao = "v1" },
        quadroDeRemanejamento = new[] { new { modalidadeCodigo = "AC", destinos = Array.Empty<string>() } },
    };
}
