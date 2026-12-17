namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

internal sealed class ApoioDoRecebimentoDeRetornoDeTeste(CascadingFixture fixture)
{
    public async Task<(Guid[] Lotes, Guid[] Recebimentos, Guid[] Lancamentos, IReadOnlyList<LancamentoVigente> Notas)> RegistrosAsync(Cenario cenario)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid etapa = cenario.Processo.EtapaDoEnemId;
        Guid[] lotes = await banco.LotesDeNotasDoEnem.Where(l => l.EtapaProcessoId == etapa).Select(l => l.Id).ToArrayAsync();
        Guid[] recebimentos = await banco.RecebimentosDePartesDoEnvio.Where(r => lotes.Contains(r.ImportacaoId)).Select(r => r.Id).ToArrayAsync();
        Guid[] lancamentos = await banco.LancamentosDeNota.Where(l => l.EtapaProcessoId == etapa).Select(l => l.Id).ToArrayAsync();
        IReadOnlyList<LancamentoVigente> notas = await escopo.ServiceProvider.GetRequiredService<ILancamentosDeNotaReader>()
            .ListarVigentesAsync(etapa, [.. cenario.Inscricoes.Values]);
        return (lotes, recebimentos, lancamentos, notas);
    }

    public static async Task<HttpResponseMessage> ImportarNaParteAsync(HttpClient client, Cenario cenario, byte[] arquivo, Guid envio)
    {
        using MultipartFormDataContent formulario = Formulario(arquivo, envioId: envio.ToString(), numeroDaParte: "1");
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, cenario.Base, formulario);
        return await client.SendAsync(pedido);
    }

    public static async Task<(Guid Lote, Guid Recebimento)> ConferirRespostaAsync(HttpResponseMessage resposta, HttpStatusCode status, Guid envio, bool registrado, bool ultimo)
    {
        resposta.StatusCode.Should().Be(status, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        JsonElement raiz = documento.RootElement;
        JsonElement recebimento = raiz.GetProperty("recebimento");
        recebimento.GetProperty("envioId").GetGuid().Should().Be(envio);
        recebimento.GetProperty("numeroDaParte").GetInt32().Should().Be(1);
        recebimento.GetProperty("registrado").GetBoolean().Should().Be(registrado);
        recebimento.GetProperty("doUltimoEnvio").GetBoolean().Should().Be(ultimo);
        return (raiz.GetProperty("id").GetGuid(), recebimento.GetProperty("id").GetGuid());
    }
}
