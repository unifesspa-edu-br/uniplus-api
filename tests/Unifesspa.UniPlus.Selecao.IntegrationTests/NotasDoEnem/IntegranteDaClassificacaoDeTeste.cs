namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using ProcessosSeletivos.PareceresDaClassificacao;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>
/// Um integrante da banca avaliadora da classificação, com a permissão, a designação e um motivo favorável na fase do resultado, que dá
/// parecer e consulta pelas rotas da banca.
/// </summary>
internal sealed record IntegranteDaClassificacaoDeTeste(
    WebApplicationFactory<HostAssemblyMarker> Api, Guid ProcessoId, Guid BancaId, string Conta, Guid MotivoId)
{
    /// <param name="host">O host em que a fase do resultado tem a banca.</param>
    internal static async Task<IntegranteDaClassificacaoDeTeste> DesignarAsync(
        CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> host, ApoioDoCalculoPelaRota apoio, Cenario cenario)
    {
        Guid processo = cenario.Processo.ProcessoId;
        AtoAutorizadoDaBanca ato = await AtoAsync(host, processo);
        string conta = Guid.NewGuid().ToString();
        await ProcessoDoEnemPublicadoDeTeste.DesignarAsync(
            fixture, (processo, ato), new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), FuncaoNaBanca.Integrante);
        await ConcederAsync(fixture, conta);
        Guid motivo = await apoio.NoBancoAsync(db => OferecerMotivoAsync(db, processo));
        return new(host, processo, ato.Vinculos.BancaId, conta, motivo);
    }

    internal Task<HttpResponseMessage> ParecerFavoravelAsync(Guid calculoId, params Guid[] inscricoes) =>
        EnviarAsync(HttpMethod.Post, string.Empty, new { calculoId, motivoId = MotivoId, inscricaoIds = inscricoes });

    /// <returns>Quantas inscrições a consulta da banca devolve com o filtro das que ainda precisam de parecer.</returns>
    internal async Task<int> PendentesAsync(Guid calculoId) =>
        (await CorpoAsync(await EnviarAsync(HttpMethod.Get, $"?calculoId={calculoId}&situacaoDoParecer=PENDENTE"), HttpStatusCode.OK))
            .GetArrayLength();

    private static async Task<AtoAutorizadoDaBanca> AtoAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid processoId)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        ConfiguracaoVigente vigente = (await escopo.ServiceProvider.GetRequiredService<ConfiguracaoVigenteDoProcesso>()
            .LerAsync(processoId, DateTimeOffset.UtcNow, CancellationToken.None)).Value!;
        return AtoAutorizadoDaBanca.ContextosDaClassificacao(vigente).Single();
    }

    private static async Task ConcederAsync(CascadingFixture fixture, string conta)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(
            fixture.Factory.Services, PermissaoSelecao.InscricoesEmitirParecerDeClassificacao.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Cga.OrigemId));
    }

    private static async Task<Guid> OferecerMotivoAsync(UniPlusDbContext db, Guid processoId)
    {
        Guid motivo = await MotivoDoParecerDeTeste.GravarAsync(db, SentidoDoMotivo.Favoravel);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao,
                subclassificacao, sentido, tipo_fase_origem_id, versao_do_edital_de_entrada, created_at)
            SELECT gen_random_uuid(), {processoId}, id, tipo, codigo, descricao, subclassificacao, sentido,
                {FaseDoResultadoDeTeste.Fase.TipoFaseOrigemId}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivo}
            """);
        return motivo;
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string complemento, object? corpo = null)
    {
        using HttpClient cliente = Api.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(
            $"/api/selecao/processos-seletivos/{ProcessoId}/fases/{FaseDoResultadoDeTeste.Fase.Id}/bancas/{BancaId}/pareceres-da-classificacao{complemento}",
            UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
        if (corpo is not null)
        {
            pedido.Content = JsonContent.Create(corpo);
            pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        }

        return await cliente.SendAsync(pedido);
    }
}
