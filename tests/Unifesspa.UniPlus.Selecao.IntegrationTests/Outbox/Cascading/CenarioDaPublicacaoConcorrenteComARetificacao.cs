namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Wolverine;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// Um processo publicado, num host derivado do da coleção, em que o teste segura a confirmação da publicação de um item ou a da
/// retificação e dispara a outra operação, real, enquanto a primeira ainda tem a trava do processo. A espera pela trava é longa,
/// para a segunda esperar a liberação em vez de ser recusada.
/// </summary>
internal sealed class CenarioDaPublicacaoConcorrenteComARetificacao : IAsyncDisposable
{
    private const int DiasDeProrrogacao = 10;

    private static readonly TimeSpan EsperaPelaTrava = TimeSpan.FromSeconds(30);

    private readonly WebApplicationFactory<HostAssemblyMarker> _host;

    private CenarioDaPublicacaoConcorrenteComARetificacao(ProcessoComResultadosPreliminares processo)
    {
        Processo = processo;
        _host = processo.Api.WithWebHostBuilder(ConfigurarOHost);
        Cliente = _host.CreateClient();
    }

    internal ProcessoComResultadosPreliminares Processo { get; }

    internal HttpClient Cliente { get; }

    internal ControleDaConfirmacaoDaRetificacao RetencaoDaRetificacao { get; } = new();

    internal RetencaoDaConfirmacaoDaPublicacaoDoItem RetencaoDaPublicacao { get; } = new();

    internal ConexoesDasRetificacoes Conexoes { get; } = new();

    internal IServiceProvider Servicos => _host.Services;

    internal static async Task<CenarioDaPublicacaoConcorrenteComARetificacao> CriarAsync(CascadingFixture fixture, string nome, bool comPreenchimentoAlteravel = false) =>
        new(await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nome, comPreenchimentoAlteravel: comPreenchimentoAlteravel));

    /// <summary>Retifica pelo comando real, prorrogando a fase, com ou sem o ciclo novo do preliminar da fase declarado.</summary>
    internal async Task<Result> RetificarAsync(Guid documentoId, bool declarandoOCicloNovo, string numero = "001/2026-R1")
    {
        Conexoes.Marcar(documentoId);
        RetificarProcessoSeletivoCommand comando = await RetificacaoPeloBarramentoDeTeste.ComandoAsync(
            Servicos, Processo.ProcessoId, "Prorrogação do prazo da fase", numero, documentoId, DadosDoAtoDeTeste.Retificacao, ProrrogarAPrimeiraFase);
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();

        return await RetificacaoPeloBarramentoDeTeste.InvocarAsync(
            escopo.ServiceProvider.GetRequiredService<IMessageBus>(), declarandoOCicloNovo ? comando with { CiclosNovos = [CicloDoPreliminarDaFase()] } : comando);
    }

    /// <summary>Publica o item pelo endpoint do host derivado.</summary>
    internal Task<HttpResponseMessage> PublicarOItemAsync(Guid itemId, Guid documento) =>
        PublicarProdutoDoEditalEndpointTests.PublicarAsync(Cliente, Processo.ProcessoId, itemId, documento);

    /// <summary>
    /// Espera o banco registrar uma sessão parada na trava da linha do processo seletivo retida pela conexão <paramref name="pidDaQuemSegura"/>:
    /// prova que é a segunda operação, e não outra coisa, que espera pela primeira.
    /// </summary>
    internal async Task AguardarOutraOperacaoEsperandoAsync(int pidDaQuemSegura)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(20));
        try
        {
            while (await SessoesEsperandoAsync(pidDaQuemSegura, prazo.Token) == 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50), prazo.Token);
            }
        }
        catch (OperationCanceledException cancelamento) when (prazo.IsCancellationRequested)
        {
            throw new TimeoutException($"Nenhuma sessão ficou esperando pela trava do processo seletivo retida pela conexão {pidDaQuemSegura.ToString(CultureInfo.InvariantCulture)}.", cancelamento);
        }
    }

    public async ValueTask DisposeAsync()
    {
        RetencaoDaRetificacao.Liberar();
        RetencaoDaPublicacao.Liberar();
        Cliente.Dispose();
        await _host.DisposeAsync();
    }

    internal static CicloNovoNoPedido CicloDoPreliminarDaFase() =>
        new(ProcessoComResultadosPreliminares.ChaveDaFase, null, ProcessoComResultadosPreliminares.TipoDaFase, PedidoDaRetificacaoComCiclosNovos.Preliminar);

    private static void ProrrogarAPrimeiraFase(JsonObject configuracao) => MudarOFimDaPrimeiraFase(configuracao, DiasDeProrrogacao);

    private void ConfigurarOHost(IWebHostBuilder construtor)
    {
        construtor.ConfigureAppConfiguration((_, configuracao) => configuracao.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TravaDoProcesso:EsperaMaxima"] = EsperaPelaTrava.ToString("c", CultureInfo.InvariantCulture),
        }));
        construtor.ConfigureTestServices(servicos => servicos.ConfigureDbContext<MonolitoDbContext>(
            opcoes => opcoes.AddInterceptors(RetencaoDaRetificacao, RetencaoDaPublicacao, Conexoes)));
    }

    private async Task<int> SessoesEsperandoAsync(int pidDaQuemSegura, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        return await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM pg_stat_activity
            WHERE datname = current_database()
              AND {pidDaQuemSegura} = ANY(pg_blocking_pids(pid))
              AND query LIKE {EstadoDaRetificacaoNoBanco.PadraoDaConsultaDaTravaDoProcesso}
            """).SingleAsync(cancellationToken);
    }
}
