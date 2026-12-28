namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

internal static class ApoioDasDecisoesPorAplicar
{
    internal const string CalculoDefasado = "uniplus.selecao.classificacao.calculo_defasado";

    internal static string Rota(Cenario cenario) =>
        $"{RotaDosCalculos(cenario)}/decisoes-de-recurso-por-aplicar";

    internal static async Task<string?[]> ImpedimentosDoDefinitivoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        string rota = $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/produtos-previstos/{HostComCalculoDeTeste.Definitivo.Id}/impedimentos-da-publicacao";
        JsonElement resposta = await CorpoAsync(await ConsultarAsync(host, rota), HttpStatusCode.OK);
        return [.. resposta.GetProperty("impedimentosDaPrimeiraPublicacao").EnumerateArray()
            .Select(static impedimento => impedimento.GetProperty("codigo").GetString())];
    }

    internal static async Task<JsonElement> ListarAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario) =>
        await CorpoAsync(await ConsultarAsync(host, Rota(cenario)), HttpStatusCode.OK);

    internal static async Task<JsonElement> ReenviarAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid decisao, string chave)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Post, $"{Rota(cenario)}/{decisao}/reenvios", Marlene, chave);
        return await CorpoAsync(resposta, HttpStatusCode.OK);
    }

    internal static void ConferirResultado(JsonElement resposta, string resultado)
    {
        resposta.GetProperty("resultado").GetProperty("codigo").GetString().Should().Be(resultado);
        resposta.GetProperty("causa").ValueKind.Should().Be(JsonValueKind.Null);
    }

    internal static async Task ConferirEfeitosAsync(WebApplicationFactory<HostAssemblyMarker> host,
        DecisaoDeRecursoSobreNotaEvent evento, int avaliacoes, int origens, int marcas, int reenvios)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.Set<AvaliacaoDaEtapa>().CountAsync(a => a.DecisaoId == evento.DecisaoId)).Should().Be(avaliacoes);
        (await banco.Set<OrigemDeDecisaoDeRecursoDaNota>().CountAsync(o => o.DecisaoId == evento.DecisaoId)).Should().Be(origens);
        (await banco.Set<DecisaoComNotaProcessada>().CountAsync(p => p.DecisaoId == evento.DecisaoId)).Should().Be(marcas);
        (await banco.Set<ReenvioDaDecisaoSobreNota>().CountAsync(r => r.DecisaoId == evento.DecisaoId)).Should().Be(reenvios);
    }
}
