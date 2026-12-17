namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

internal sealed class CenarioDaComposicaoConcorrenteComARetirada : IAsyncDisposable
{
    private const string NumeroDaPortaria = "PORTARIA 3860/2026";
    private readonly CascadingFixture _fixture;
    private readonly HostDaComposicaoConcorrente _host;
    private string _conta = string.Empty;

    internal CenarioDaComposicaoConcorrenteComARetirada(CascadingFixture fixture)
    {
        _fixture = fixture;
        _host = new(fixture, Retencao);
        Cliente = _host.Cliente;
    }

    internal HttpClient Cliente { get; }
    internal RetencaoDaConfirmacaoDaComposicao Retencao { get; } = new();

    internal async Task PrepararComposicaoAsync(Guid processo, Guid banca)
    {
        _conta = await ApoioDaComposicaoConcorrente.CriarContaComDesignacaoAsync(_fixture.Factory.Services);
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(_fixture.Factory.Services, async contexto =>
        {
            contexto.AddRange(CriarDesignacao(banca, FuncaoNaBanca.Presidencia), CriarDesignacao(banca, FuncaoNaBanca.Integrante),
                CriarDesignacao(banca, FuncaoNaBanca.Integrante));
            await contexto.SaveChangesAsync();
            (await contexto.Set<PortariaDeDesignacao>().AnyAsync(portaria => portaria.ProcessoSeletivoId == processo && portaria.Numero == NumeroDaPortaria)).Should().BeFalse();
        });
    }

    private static DesignacaoNaBanca CriarDesignacao(Guid banca, FuncaoNaBanca funcao) =>
        CenarioDeDesignacaoEmBanca.NovaDesignacao(banca, funcao, new PessoaDaBanca("emissor", Guid.NewGuid().ToString()), DateTimeOffset.UtcNow.AddDays(-1));

    internal Task<HttpResponseMessage> ConfirmarAsync(Guid processo, Guid fase, Guid banca) =>
        ApoioDaComposicaoConcorrente.EnviarAsync(Cliente, _conta,
            $"/api/selecao/processos-seletivos/{processo}/fases/{fase}/bancas/{banca}/designacoes/confirmacao",
            new { numeroDaPortaria = NumeroDaPortaria });

    internal Task AguardarRetificacaoBloqueadaAsync(int sessaoDaComposicao, Task<HttpResponseMessage> retificacao) =>
        EsperaPorCondicao.AguardarAsync(token => RetificacaoBloqueadaAsync(sessaoDaComposicao, token),
            TimeSpan.FromSeconds(20), async () =>
            {
                string sessoes = await DescreverSessoesAsync();
                string resposta = await DescreverRetificacaoAsync(retificacao);
                return $"A retificação não ficou esperando pela banca sem bloqueio da composição.\n{resposta}\n{sessoes}";
            });

    private async Task<string> DescreverSessoesAsync()
    {
        return await EstadoDaRetificacaoNoBanco.ConsultarAsync(_fixture.Factory.Services, async contexto =>
        {
            List<string> sessoes = await contexto.Database.SqlQuery<string>($"""
                SELECT format('pid=%s state=%s wait_event_type=%s wait_event=%s bloqueadores=%s query=%s',
                    pid, state, wait_event_type, wait_event, pg_blocking_pids(pid), left(query, 160)) AS "Value"
                FROM pg_stat_activity WHERE datname = current_database() AND pid <> pg_backend_pid() ORDER BY pid
                """).ToListAsync();
            return string.Join('\n', sessoes);
        });
    }

    private static async Task<string> DescreverRetificacaoAsync(Task<HttpResponseMessage> retificacao)
    {
        if (!retificacao.IsCompleted) return "Retificação ainda em andamento.";
        if (!retificacao.IsCompletedSuccessfully) return $"Retificação terminada com estado {retificacao.Status}: {retificacao.Exception}";
        HttpResponseMessage resposta = await retificacao;
        return $"Retificação: HTTP {(int)resposta.StatusCode}, corpo: {await resposta.Content.ReadAsStringAsync()}";
    }

    private async Task<bool> RetificacaoBloqueadaAsync(int sessaoDaComposicao, CancellationToken cancellationToken) =>
        await EstadoDaRetificacaoNoBanco.SessoesEsperandoAsync(_fixture.Factory.Services, sessaoDaComposicao,
            "%selecao.bancas%FOR UPDATE%", null, true, true, cancellationToken) > 0;

    internal async Task ConferirRespostasEEstadoAsync(HttpResponseMessage confirmada, HttpResponseMessage recusada,
        Guid processo, Guid banca, JsonObject vigente)
    {
        confirmada.StatusCode.Should().Be(HttpStatusCode.NoContent, await confirmada.Content.ReadAsStringAsync());
        await ApoioDaComposicaoConcorrente.ConferirRecusaAsync(recusada, ApoioDaComposicaoConcorrente.CodigoNaRespostaDaBancaComDesignacao);
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(Cliente, processo);
        JsonNode.DeepEquals(atual, vigente).Should().BeTrue();
        await ConferirGravacaoAsync(processo, banca);
    }

    private async Task ConferirGravacaoAsync(Guid processo, Guid banca)
    {
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(_fixture.Factory.Services, async contexto =>
        {
            (await contexto.Set<VersaoConfiguracao>().CountAsync(versao => versao.ProcessoSeletivoId == processo)).Should().Be(2);
            (await contexto.Set<IdentidadeDaBanca>().SingleAsync(item => item.Id == banca)).RetiradaNaVersao.Should().BeNull();
            PortariaDeDesignacao portaria = await contexto.Set<PortariaDeDesignacao>().SingleAsync(item => item.ProcessoSeletivoId == processo && item.Numero == NumeroDaPortaria);
            List<DesignacaoNaBanca> designacoes = await contexto.Set<DesignacaoNaBanca>().Where(item => item.BancaId == banca).ToListAsync();
            designacoes.Should().HaveCount(3).And.OnlyContain(item => item.PortariaId == portaria.Id && item.DesignadaEm != null && item.VersaoConfiguracaoId != null);
        });
    }

    public async ValueTask DisposeAsync()
    {
        Retencao.Liberar();
        await _host.DisposeAsync();
    }
}
