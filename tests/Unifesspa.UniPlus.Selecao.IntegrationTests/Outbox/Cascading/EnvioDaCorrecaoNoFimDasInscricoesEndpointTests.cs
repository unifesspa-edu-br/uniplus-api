namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class EnvioDaCorrecaoNoFimDasInscricoesEndpointTests(InstantesEmResiduoFixture fixture)
{
    private static readonly DateTimeOffset FimDasInscricoes = new(2027, 3, 20, 23, 59, 0, TimeSpan.Zero);
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Theory]
    [InlineData(0, HttpStatusCode.OK)]
    [InlineData(1, HttpStatusCode.UnprocessableEntity)]
    public async Task Enviar_ArquivoDaCorrecaoNoLimiteDoPeriodo_RespeitaFimInclusivo(int ticksDepoisDoFim, HttpStatusCode esperado)
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid arquivo = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        await _apoio.VerificarArquivoAsync(arquivo);
        string anterior = _apoio.ConteudoEnviado(processo);
        string correcaoAnterior = EstadoDaCorrecao(processo, arquivo);
        fixture.Factory.Relogio.ParaNo(FimDasInscricoes.AddTicks(ticksDepoisDoFim));
        using HttpResponseMessage envio = await EnviarAsync(processo);
        string corpo = await envio.Content.ReadAsStringAsync();
        envio.StatusCode.Should().Be(esperado, corpo);
        if (ticksDepoisDoFim == 0) return;
        corpo.Should().Contain("inscricao.fora_do_periodo");
        _apoio.ConteudoEnviado(processo).Should().Be(anterior);
        EstadoDaCorrecao(processo, arquivo).Should().Be(correcaoAnterior);
    }

    private string EstadoDaCorrecao(Guid processo, Guid arquivo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        List<CorrecaoPendenteRecord> correcoes = db.CorrecoesPendentes.AsNoTracking().Where(c => c.InscricaoId == inscricao).OrderBy(c => c.Id).ToList();
        Guid[] ids = [.. correcoes.Select(static c => c.Id)];
        return JsonSerializer.Serialize(new
        {
            Correcoes = correcoes,
            Documentos = db.ApresentacoesDaCorrecaoPendente.AsNoTracking()
            .Where(d => ids.Contains(d.CorrecaoPendenteId)).OrderBy(d => d.Id).ToList(),
            Arquivo = _apoio.EstadoDoArquivo(arquivo)
        });
    }

    private async Task<HttpResponseMessage> EnviarAsync(Guid processo)
    {
        using HttpResponseMessage leitura = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        object pedido = InscricaoPelaBordaDeTeste.PedidoDeEnvio(json.RootElement);
        await using WebApplicationFactory<HostAssemblyMarker> host = _apoio.HostComGeoQueConfirma();
        return await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo, pedido, true, leitura.Headers.ETag!.Tag, "/envio", host);
    }
}
