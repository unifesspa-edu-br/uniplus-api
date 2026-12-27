namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CorrecaoDeRecursoDuranteOCalculoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "O cálculo espera a decisão e recusa a correção ainda por aplicar")]
    public async Task Calcular_DecisaoNaoConfirmada_EsperaERecusaCorrecaoPorAplicar()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await using WebApplicationFactory<HostAssemblyMarker> hostComEspera = EsperaPelaTravaNoHost.Derivar(host);
        hostComEspera.CreateClient().Dispose();
        JulgamentoDeRecurso julgamento = await MontarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        await GravarDecisaoEPedirCalculoAsync(hostComEspera, cenario, julgamento);
        (await _apoio.GravadosAsync(cenario)).Should().BeEmpty();
    }

    private async Task GravarDecisaoEPedirCalculoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario,
        JulgamentoDeRecurso julgamento)
    {
        TransacaoDoRepositorio transacao = await TransacaoDoRepositorio.IniciarAsync(fixture.Factory.Services, EsperaPelaTravaNoHost.EsperaLonga);
        await using (transacao)
        {
            await transacao.Processos.TravarSemImpedirLinhasFilhasAsync(cenario.Processo.ProcessoId);
            await DecisaoDeRecursoSobreNotaDeTeste.GravarAsync(transacao.Servicos, julgamento);
            int pid = transacao.Pid;
            Task<HttpResponseMessage> pedido = PedirAsync(host, cenario);
            await ConfirmarDecisaoDepoisDaEsperaAsync(transacao, pid, pedido);
        }
    }

    private async Task ConfirmarDecisaoDepoisDaEsperaAsync(TransacaoDoRepositorio transacao, int pid, Task<HttpResponseMessage> pedido)
    {
        bool confirmada = false;
        try
        {
            await AguardarCalculoAsync(pid, "O cálculo não esperou a decisão na linha do processo.");
            await transacao.ConfirmarAsync();
            confirmada = true;
        }
        finally
        {
            await EncerrarDecisaoEAguardarCalculoAsync(transacao, pedido, confirmada);
        }
    }

    private static async Task EncerrarDecisaoEAguardarCalculoAsync(TransacaoDoRepositorio transacao, Task<HttpResponseMessage> pedido, bool confirmada)
    {
        try
        {
            if (!confirmada) await transacao.Banco.Database.RollbackTransactionAsync();
        }
        finally
        {
            using HttpResponseMessage resposta = await pedido;
            if (confirmada) await ConferirRecusaAsync(resposta, 1);
        }
    }

    [Fact(DisplayName = "O cálculo espera a aplicação da correção e classifica com a nota corrigida")]
    public async Task Calcular_CorrecaoEmAplicacao_EsperaEUsaNotaCorrigida()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await using WebApplicationFactory<HostAssemblyMarker> hostComEspera = EsperaPelaTravaNoHost.Derivar(host);
        hostComEspera.CreateClient().Dispose();
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        await AplicarEPedirAsync(host, hostComEspera, cenario, evento);
        await ConferirResultadoAsync(host, cenario);
    }

    [Fact(DisplayName = "A decisão espera o cálculo, e a correção exige calcular novamente antes da publicação")]
    public async Task Decidir_CalculoEmAndamento_EsperaEExigeNovoCalculo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        host.CreateClient().Dispose();
        JulgamentoDeRecurso julgamento = await MontarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        DecisaoDeRecursoSobreNotaEvent evento = await CalcularEGravarDecisaoAsync(cenario, julgamento);
        await ConferirNotaAnteriorAsync(cenario);
        await ExigirRecusaAsync(host, cenario, 1, HostComCalculoDeTeste.Resultado.Id);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, evento);
        await ExigirCalculoAtualizadoAsync(host, cenario);
        await CorpoAsync(await PedirAsync(host, cenario), HttpStatusCode.Created);
        await ConferirNotaCorrigidaAsync(cenario);
    }

    private async Task<DecisaoDeRecursoSobreNotaEvent> CalcularEGravarDecisaoAsync(Cenario cenario, JulgamentoDeRecurso julgamento)
    {
        await using CalculoParadoDeTeste calculo = new(fixture);
        await calculo.PedirAsync(cenario);
        await using TransacaoDoRepositorio transacao = await TransacaoDoRepositorio.IniciarAsync(fixture.Factory.Services, EsperaPelaTravaNoHost.EsperaLonga);
        Task trava = transacao.Processos.TravarSemImpedirLinhasFilhasAsync(cenario.Processo.ProcessoId);
        await ConcluirCalculoDepoisDaEsperaAsync(calculo, transacao, trava);
        DecisaoDeRecursoSobreNotaEvent evento = await DecisaoDeRecursoSobreNotaDeTeste.GravarAsync(transacao.Servicos, julgamento);
        await transacao.ConfirmarAsync();
        return evento;
    }

    private async Task ConcluirCalculoDepoisDaEsperaAsync(CalculoParadoDeTeste calculo, TransacaoDoRepositorio transacao, Task trava)
    {
        try
        {
            await AguardarDecisaoAsync(transacao);
        }
        finally
        {
            await ConcluirCalculoEAguardarTravaAsync(calculo, trava);
        }
    }

    private static async Task ConcluirCalculoEAguardarTravaAsync(CalculoParadoDeTeste calculo, Task trava)
    {
        try
        {
            await CorpoAsync(await calculo.ConcluirAsync(), HttpStatusCode.Created);
        }
        finally
        {
            await trava;
        }
    }

    private async Task AguardarDecisaoAsync(TransacaoDoRepositorio transacao)
    {
        try
        {
            await ApoioDoBloqueioDaBanca.AguardarBloqueioAsync(fixture.ConnectionString, transacao.Banco);
        }
        catch (OperationCanceledException erro)
        {
            throw new TimeoutException("A decisão não esperou o cálculo na linha do processo.", erro);
        }
    }

    private async Task ConferirNotaAnteriorAsync(Cenario cenario)
    {
        (await _apoio.GravadosAsync(cenario)).Should().ContainSingle();
        List<ParticipacaoNoCalculo> participacoes = await ParticipacoesAsync(_apoio, cenario);
        ParticipacaoNoCalculo anterior = participacoes.Single(p => p.InscricaoId == cenario.Inscricoes[1]);
        anterior.NotaFinal.Should().Be(520m);
        anterior.Posicao.Should().Be(2);
        ParticipacaoNoCalculo primeira = participacoes.Single(p => p.InscricaoId == cenario.Inscricoes[0]);
        primeira.NotaFinal.Should().Be(740.24m);
        primeira.Posicao.Should().Be(1);
    }

    private async Task ExigirCalculoAtualizadoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        int atos = await EstadoDaRetificacaoNoBanco.AtosDoProcessoAsync(fixture.Factory.Services, cenario.Processo.ProcessoId);
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(fixture.Factory, cenario.Processo.ProcessoId,
            TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");
        using HttpClient cliente = host.CreateClient();
        JsonElement recusa = await CorpoAsync(await PublicarProdutoDoEditalEndpointTests.PublicarAsync(cliente, cenario.Processo.ProcessoId,
            HostComCalculoDeTeste.Resultado.Id, documento), HttpStatusCode.UnprocessableEntity);
        recusa.GetRawText().Should().Contain(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);
        (await EstadoDaRetificacaoNoBanco.AtosDoProcessoAsync(fixture.Factory.Services, cenario.Processo.ProcessoId)).Should().Be(atos);
    }

    private async Task ConferirNotaCorrigidaAsync(Cenario cenario)
    {
        List<CalculoDaClassificacao> calculos = await _apoio.GravadosAsync(cenario);
        calculos.Should().HaveCount(2);
        List<ParticipacaoNoCalculo> participacoes = await ParticipacoesAsync(_apoio, cenario);
        ParticipacaoNoCalculo corrigida = participacoes.Single(p => p.CalculoId == calculos[1].Id && p.InscricaoId == cenario.Inscricoes[1]);
        corrigida.NotaFinal.Should().Be(900m);
        corrigida.Posicao.Should().Be(1);
    }

    private async Task AplicarEPedirAsync(WebApplicationFactory<HostAssemblyMarker> host, WebApplicationFactory<HostAssemblyMarker> hostComEspera,
        Cenario cenario, DecisaoDeRecursoSobreNotaEvent evento)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        int pid = ApoioDoBloqueioDaBanca.PidDoBackend(banco);
        await AplicarAsync(escopo.ServiceProvider, evento);
        Task<HttpResponseMessage> pedido = PedirAsync(hostComEspera, cenario);
        await ConfirmarDepoisDaEsperaAsync(transacao, pid, pedido);
    }

    private async Task ConfirmarDepoisDaEsperaAsync(IDbContextTransaction transacao, int pid, Task<HttpResponseMessage> pedido)
    {
        bool confirmada = false;
        try
        {
            await AguardarCalculoAsync(pid, "O cálculo não esperou a aplicação da correção na linha do processo.");
            await transacao.CommitAsync();
            confirmada = true;
        }
        finally
        {
            await transacao.DisposeAsync();
            using HttpResponseMessage resposta = await pedido;
            if (confirmada) await CorpoAsync(resposta, HttpStatusCode.Created);
        }
    }

    private Task AguardarCalculoAsync(int pid, string mensagem) => EsperaPorCondicao.AguardarAsync(
        async prazo => await EstadoDaRetificacaoNoBanco.SessoesEsperandoAsync(fixture.Factory.Services, pid,
            "%selecao.processos_seletivos%FOR SHARE%", null, true, false, prazo) > 0,
        TimeSpan.FromSeconds(15), () => Task.FromResult(mensagem));

    private async Task ConferirResultadoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        (await _apoio.GravadosAsync(cenario)).Should().ContainSingle();
        List<ParticipacaoNoCalculo> participacoes = await ParticipacoesAsync(_apoio, cenario);
        ParticipacaoNoCalculo corrigida = participacoes.Single(p => p.InscricaoId == cenario.Inscricoes[1]);
        corrigida.NotaFinal.Should().Be(900m);
        corrigida.Posicao.Should().Be(1);
        participacoes.Single(p => p.InscricaoId == cenario.Inscricoes[0]).Posicao.Should().Be(2);
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        (await escopo.ServiceProvider.GetRequiredService<ILeitorDasCorrecoesDoRecurso>()
            .ContarPorAplicarAsync(cenario.Processo.ProcessoId, default)).Should().Be(0);
    }
}
