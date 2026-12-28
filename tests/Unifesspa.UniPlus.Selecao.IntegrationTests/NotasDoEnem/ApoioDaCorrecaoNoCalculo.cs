namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Events.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

internal static class ApoioDaCorrecaoNoCalculo
{
    internal static async Task<Guid> PublicarPreliminarAsync(CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario,
        bool comPareceres = false)
    {
        JsonElement calculo = await CorpoAsync(await PedirAsync(host, cenario), HttpStatusCode.Created);
        if (comPareceres) await DocumentoPelaRotaDeTeste.DarPareceresAsync(fixture, calculo.GetProperty("id").GetGuid());
        using HttpClient cliente = host.CreateClient();
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(fixture.Factory, cenario.Processo.ProcessoId,
            TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");
        JsonElement publicacao = await CorpoAsync(await PublicarProdutoDoEditalEndpointTests.PublicarAsync(cliente, cenario.Processo.ProcessoId,
            HostComCalculoDeTeste.Resultado.Id, documento), HttpStatusCode.Created);
        return publicacao.GetProperty("atoId").GetGuid();
    }

    internal static async Task<DecisaoDeRecursoSobreNotaEvent> CriarDecisaoAsync(
        CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, SentidoDoMotivo sentido,
        IReadOnlyList<NotaInformadaNaProposta>? notas = null)
    {
        JulgamentoDeRecurso julgamento = await MontarDecisaoAsync(fixture, host, cenario, sentido, notas);
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        return await DecisaoDeRecursoSobreNotaDeTeste.GravarAsync(escopo.ServiceProvider, julgamento);
    }

    internal static Task<JulgamentoDeRecurso> MontarDecisaoAsync(
        CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, SentidoDoMotivo sentido,
        IReadOnlyList<NotaInformadaNaProposta>? notas = null)
    {
        Guid inscricao = cenario.Inscricoes[1];
        notas ??= [.. AreaDoEnem.Todas.Select(area => new NotaInformadaNaProposta(ProcessoDoEnemPublicadoDeTeste.Edicao, area, 900m, SituacaoDaProvaNoEnem.Presente))];
        return DecisaoDeRecursoSobreNotaDeTeste.MontarAsync(fixture, host, cenario, inscricao, notas, sentido);
    }

    internal static Task AplicarAsync(IServiceProvider servicos, DecisaoDeRecursoSobreNotaEvent evento) =>
        DecisaoDeRecursoSobreNotaHandler.Handle(evento, servicos.GetRequiredService<AplicacaoDaDecisaoSobreNota>(),
            servicos.GetRequiredService<IUnitOfWork>(), default);

    internal static Task<List<ParticipacaoNoCalculo>> ParticipacoesAsync(ApoioDoCalculoPelaRota apoio, Cenario cenario) =>
        apoio.NoBancoAsync(db => db.Set<ParticipacaoNoCalculo>().AsNoTracking()
            .Where(p => cenario.Inscricoes.Values.Contains(p.InscricaoId)).ToListAsync());

    internal static async Task ExigirRecusaAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, int quantidade, Guid? item = null)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        (await escopo.ServiceProvider.GetRequiredService<ILeitorDasCorrecoesDoRecurso>()
            .ContarPorAplicarAsync(cenario.Processo.ProcessoId, default)).Should().Be(quantidade);
        using HttpResponseMessage resposta = await PedirAsync(host, cenario, item: item ?? HostComCalculoDeTeste.Definitivo.Id);
        await ConferirRecusaAsync(resposta, quantidade);
    }

    internal static async Task ConferirRecusaAsync(HttpResponseMessage respostaHttp, int quantidade)
    {
        JsonElement resposta = await CorpoAsync(respostaHttp, HttpStatusCode.UnprocessableEntity);
        JsonElement[] erros = resposta.TryGetProperty("errors", out JsonElement lista) ? [.. lista.EnumerateArray()] : [resposta];
        JsonElement erro = erros.Should().ContainSingle("a decisão por processar é o único impedimento").Which;
        erro.GetProperty("code").GetString().Should().Be("uniplus.selecao.classificacao.correcao_de_recurso_por_aplicar");
        erro.ToString().Should().Contain($"processadas: {quantidade}.", "a recusa deve informar a quantidade por aplicar");
    }
}
