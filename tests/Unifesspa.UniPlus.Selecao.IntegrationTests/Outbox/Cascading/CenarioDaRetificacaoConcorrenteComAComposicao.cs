namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CenarioDeProcessoComDuasBancas;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

internal sealed class CenarioDaRetificacaoConcorrenteComAComposicao : IAsyncDisposable
{
    private readonly CascadingFixture _fixture;
    private readonly HostDaComposicaoConcorrente _host;
    internal ControleDaConfirmacaoDaRetificacao Retencao { get; } = new();
    internal HttpClient Cliente { get; }

    internal CenarioDaRetificacaoConcorrenteComAComposicao(CascadingFixture fixture)
    {
        _fixture = fixture;
        _host = new(fixture, Retencao);
        Cliente = _host.Cliente;
    }

    internal async Task<(Task<HttpResponseMessage> Operacao, int Sessao)> ReterRetificacaoAsync(Guid processo, JsonObject vigente)
    {
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(_fixture.Factory, processo);
        Retencao.Armar(processo, ComportamentoNaConfirmacao.Reter, 3);
        Task<HttpResponseMessage> operacao = EnviarComAConfiguracaoAsync(Cliente, processo, documento, SemBancaRetirada(vigente));
        ConteudoDaTransacaoDaRetificacao conteudo = await Retencao.AguardarObservadoAsync();
        return (operacao, conteudo.PidDaConexao);
    }

    internal async Task<HttpResponseMessage> IncluirAsync(Guid processo, Guid fase, Guid banca)
    {
        string conta = await ApoioDaComposicaoConcorrente.CriarContaComDesignacaoAsync(_fixture.Factory.Services);
        return await ApoioDaComposicaoConcorrente.EnviarAsync(Cliente, conta,
            $"/api/selecao/processos-seletivos/{processo}/fases/{fase}/bancas/{banca}/designacoes",
            new { pessoaDaPortariaId = Guid.NewGuid(), titularidade = "TITULAR", funcao = "INTEGRANTE", vigenteDe = DateTimeOffset.UtcNow, vigenteAte = (DateTimeOffset?)null });
    }

    internal async Task AguardarComposicaoBloqueadaAsync(int sessao)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(20));
        await EsperaPorCondicao.AguardarAsync(async token => await EstadoDaRetificacaoNoBanco.SessoesEsperandoAsync(
            _fixture.Factory.Services, sessao, "%selecao.bancas%FOR SHARE%", null, false, false, token) > 0, prazo.Token);
    }

    /// <summary>Espera o banco registrar quem confirma parado na linha da portaria que a retificação segura.</summary>
    internal async Task AguardarEsperaPelaPortariaAsync(int sessaoDaRetificacao)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(20));
        await EsperaPorCondicao.AguardarAsync(async token => await EstadoDaRetificacaoNoBanco.SessoesEsperandoAsync(
            _fixture.Factory.Services, sessaoDaRetificacao, "%portarias_de_designacao%FOR SHARE%", null, true, false, token) > 0, prazo.Token);
    }

    internal async Task ConferirConfirmacaoEsperandoPortariaAsync(int sessaoDaRetificacao, Task<HttpResponseMessage> confirmacao)
    {
        await AguardarEsperaPelaPortariaAsync(sessaoDaRetificacao);
        confirmacao.IsCompleted.Should().BeFalse();
    }

    internal async Task ConferirSemBloqueadoresAsync(int sessao)
    {
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(_fixture.Factory.Services, async contexto =>
        {
            bool livre = await contexto.Database.SqlQuery<bool>($"SELECT cardinality(pg_blocking_pids({sessao})) = 0 AS \"Value\"").SingleAsync();
            livre.Should().BeTrue();
        });
    }

    internal async Task ConferirRetiradaAsync(Guid processo, Guid banca)
    {
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(Cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(3);
        ConferirBancasDaFase(atual, BancaMantida);
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(_fixture.Factory.Services, async contexto =>
        {
            (await contexto.Set<VersaoConfiguracao>().CountAsync(item => item.ProcessoSeletivoId == processo)).Should().Be(3);
            (await contexto.Set<IdentidadeDaBanca>().SingleAsync(item => item.Id == banca)).RetiradaNaVersao.Should().Be(3);
            (await contexto.Set<DesignacaoNaBanca>().AnyAsync(item => item.BancaId == banca)).Should().BeFalse();
        });
    }

    public async ValueTask DisposeAsync()
    {
        Retencao.Liberar();
        await _host.DisposeAsync();
    }
}
