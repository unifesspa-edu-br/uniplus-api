namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Wolverine;
using Wolverine.Tracking;

using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

/// <summary>Do recurso recebido pela API ao julgamento que o consumidor abre e encaminha, no servidor e no banco reais.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class RecursoRecebidoAbreOJulgamentoTests(CascadingFixture fixture)
{
    private const string OutroTexto = "Peço também a revisão do peso da prova de matemática.";

    [Fact(DisplayName = "O recurso apresentado pela API abre o julgamento da decisão contestada e o encaminha à banca que o edital indica")]
    public async Task RecursoApresentado_AbreOJulgamentoEEncaminha()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);

        using HttpResponseMessage resposta = await cenario.ApresentarAsync(Pedido());

        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        JulgamentoDeRecurso julgamento = await EsperarOJulgamentoAsync(cenario.ProcessoId);
        julgamento.Contestada.Lugar.TipoFaseOrigemId.Should().Be(Classificacao.TipoFaseOrigemId);
        julgamento.Recursos.Should().ContainSingle();
        EncaminhamentoDoRecurso encaminhamento = julgamento.Encaminhamentos.Should().ContainSingle().Subject;
        (encaminhamento.BancaId, encaminhamento.VersaoRegenteId, encaminhamento.EncaminhadoPor)
            .Should().Be((cenario.BancaDeRecursosId, cenario.VersaoDoPrazoId, null));
    }

    [Fact(DisplayName = "O envio do recurso não espera o consumidor que ainda não confirmou, e a mensagem do envio abre o julgamento que ele desfez")]
    public async Task EnvioDuranteOConsumo_NaoEspera()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        RecursoApresentado recurso = await cenario.GravarSemPublicarAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await using (ConsumoDoRecursoApresentado consumo = await IniciarConsumoAsync(escopo.ServiceProvider))
        {
            await consumo.ConsumirAsync(recurso);

            using HttpResponseMessage resposta = await cenario.AlterarAsync(Pedido(OutroTexto), "\"1\"");

            resposta.StatusCode.Should().Be(HttpStatusCode.OK, "a trava do consumidor é compartilhada e continua com ele durante o envio");
        }

        (await EsperarOJulgamentoAsync(cenario.ProcessoId)).Recursos.Should().ContainSingle();
    }

    [Fact(DisplayName = "A mesma mensagem duas vezes na fila termina com um só julgamento e um só encaminhamento, e as duas são concluídas")]
    public async Task MensagemRepetidaNaFila_AbreUmJulgamento()
    {
        RecursoApresentado recurso;
        await using (CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture))
        {
            recurso = await cenario.GravarSemPublicarAsync();
        }

        RecursoApresentadoEvent mensagem = new(recurso.ProcessoSeletivoId, recurso.Id, recurso.ApresentadoEm);
        MensagensConcluidas duas = new(recurso.Id, esperadas: 2);
        await fixture.Factory.Services.GetRequiredService<IHost>().TrackActivity().IncludeExternalTransports().DoNotAssertOnExceptionsDetected()
            .Timeout(TimeSpan.FromSeconds(60)).WaitForCondition(duas)
            .ExecuteAndWaitAsync((IMessageContext bus) => Task.WhenAll(bus.PublishAsync(mensagem).AsTask(), bus.PublishAsync(mensagem).AsTask()));

        duas.IsCompleted().Should().BeTrue();
        ExigirUmRecursoEUmEncaminhamento((await JulgamentosAsync(recurso.ProcessoSeletivoId)).Should().ContainSingle().Subject);
    }

    private static void ExigirUmRecursoEUmEncaminhamento(JulgamentoDeRecurso julgamento)
    {
        julgamento.Recursos.Should().ContainSingle();
        julgamento.Encaminhamentos.Should().ContainSingle();
    }

    private static Task<ConsumoDoRecursoApresentado> IniciarConsumoAsync(IServiceProvider servicos) => ConsumoDoRecursoApresentado.IniciarAsync(
        servicos.GetRequiredService<UniPlusDbContext>(), servicos.GetRequiredService<IJulgamentosDeRecurso>(), servicos.GetRequiredService<IRegistroCodecsEnvelope>());

    private async Task<JulgamentoDeRecurso> EsperarOJulgamentoAsync(Guid processoId)
    {
        await EsperaPorCondicao.AguardarAsync(
            async _ => (await JulgamentosAsync(processoId)).Count > 0, TimeSpan.FromSeconds(30),
            () => Task.FromResult("O consumidor não abriu o julgamento do recurso recebido."));
        return (await JulgamentosAsync(processoId)).Should().ContainSingle().Subject;
    }

    private async Task<IReadOnlyList<JulgamentoDeRecurso>> JulgamentosAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().JulgamentosDeRecurso.AsNoTracking()
            .Include(static julgamento => julgamento.Recursos).Include(static julgamento => julgamento.Encaminhamentos).AsSplitQuery()
            .Where(julgamento => julgamento.ProcessoSeletivoId == processoId).ToListAsync();
    }

    private sealed class MensagensConcluidas(Guid recursoId, int esperadas) : ITrackedCondition
    {
        private int _concluidas;

        public void Record(EnvelopeRecord record)
        {
            if (record.MessageEventType == MessageEventType.MessageSucceeded
                && record.Envelope?.Message is RecursoApresentadoEvent mensagem && mensagem.RecursoId == recursoId)
            {
                Interlocked.Increment(ref _concluidas);
            }
        }

        public bool IsCompleted() => Volatile.Read(ref _concluidas) >= esperadas;
    }
}
