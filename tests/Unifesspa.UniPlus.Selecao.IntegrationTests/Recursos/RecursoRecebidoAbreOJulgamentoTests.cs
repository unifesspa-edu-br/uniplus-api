namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Wolverine;
using Wolverine.Tracking;

using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

/// <summary>
/// Do recurso recebido ao julgamento que o consumidor abre e encaminha, pela mensagem do envio ou pela que a rotina publica de
/// novo, no servidor e no banco reais.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class RecursoRecebidoAbreOJulgamentoTests(CascadingFixture fixture)
{
    private const string OutroTexto = "Peço também a revisão do peso da prova de matemática.";

    private static readonly TimeSpan AlemDaIdadeMinima = TimeSpan.FromMinutes(16);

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

        await ExigirUmJulgamentoComDuasMensagensAsync(
            recurso, bus => Task.WhenAll(bus.PublishAsync(mensagem).AsTask(), bus.PublishAsync(mensagem).AsTask()));
    }

    [Fact(DisplayName = "O recurso gravado sem a mensagem ganha o julgamento encaminhado quando a rotina o acha depois da idade mínima")]
    public async Task RecursoSemMensagem_GanhaJulgamentoPelaRotina()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        await cenario.GravarSemPublicarAsync();
        cenario.Relogio.Advance(AlemDaIdadeMinima);

        (await cenario.RepublicarSemJulgamentoAsync()).Should().BePositive();

        JulgamentoDeRecurso julgamento = await EsperarOJulgamentoAsync(cenario.ProcessoId);
        julgamento.Recursos.Should().ContainSingle();
        julgamento.Encaminhamentos.Should().ContainSingle().Which.BancaId.Should().Be(cenario.BancaDeRecursosId);
    }

    [Fact(DisplayName = "O recurso cuja mensagem foi para a fila de erro é enviado de novo e ganha o julgamento")]
    public async Task MensagemNaFilaDeErro_RecursoGanhaJulgamento()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        RecursoApresentado recurso = await cenario.GravarSemPublicarAsync();
        await MandarParaAFilaDeErroAsync(cenario.Conexao, recurso);
        (await JulgamentosAsync(cenario.ProcessoId)).Should().BeEmpty();
        cenario.Relogio.Advance(AlemDaIdadeMinima);

        (await cenario.RepublicarSemJulgamentoAsync()).Should().BePositive();

        (await EsperarOJulgamentoAsync(cenario.ProcessoId)).Recursos.Should().ContainSingle();
    }

    [Fact(DisplayName = "Duas execuções seguidas da rotina, antes do primeiro julgamento, terminam com um só julgamento")]
    public async Task DuasExecucoes_AbremUmJulgamento()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        RecursoApresentado recurso = await cenario.GravarSemPublicarAsync();
        cenario.Relogio.Advance(AlemDaIdadeMinima);

        await ExigirUmJulgamentoComDuasMensagensAsync(recurso, _ => RepublicarDuasVezesAsync(cenario), cenario.Servidor);
    }

    private async Task ExigirUmJulgamentoComDuasMensagensAsync(
        RecursoApresentado recurso, Func<IMessageContext, Task> enviarDuas, params IHost[] outrosServidores)
    {
        MensagensConcluidas duas = new(recurso.Id, esperadas: 2);

        await fixture.Factory.Services.GetRequiredService<IHost>().TrackActivity().AlsoTrack(outrosServidores).IncludeExternalTransports()
            .DoNotAssertOnExceptionsDetected().Timeout(TimeSpan.FromSeconds(60)).WaitForCondition(duas)
            .ExecuteAndWaitAsync(enviarDuas);

        duas.IsCompleted().Should().BeTrue();
        ExigirUmRecursoEUmEncaminhamento((await JulgamentosAsync(recurso.ProcessoSeletivoId)).Should().ContainSingle().Subject);
    }

    // Com o processo travado, o consumidor da primeira mensagem ainda não gravou quando a segunda execução procura.
    private static async Task RepublicarDuasVezesAsync(CenarioDoRecursoPeloEndpoint cenario)
    {
        await using NpgsqlConnection conexao = new(cenario.Conexao);
        await conexao.OpenAsync();
        await using NpgsqlTransaction trava = await conexao.BeginTransactionAsync();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(
            conexao, $"SELECT 1 FROM selecao.processos_seletivos WHERE id = '{cenario.ProcessoId}' FOR UPDATE");
        (await cenario.RepublicarSemJulgamentoAsync()).Should().BePositive();
        (await cenario.RepublicarSemJulgamentoAsync()).Should().BePositive();
        await trava.CommitAsync();
    }

    // O banco recusa o julgamento deste processo até o consumidor esgotar as repetições.
    private async Task MandarParaAFilaDeErroAsync(string conexao, RecursoApresentado recurso)
    {
        await ExecutarAsync(conexao, RecusarOJulgamentoDe(recurso.ProcessoSeletivoId));
        try
        {
            await PublicarAsync(new RecursoApresentadoEvent(recurso.ProcessoSeletivoId, recurso.Id, recurso.ApresentadoEm));
            await EsperaPorCondicao.AguardarAsync(
                async _ => await NaFilaDeErroAsync(recurso.Id) > 0, TimeSpan.FromSeconds(60),
                () => Task.FromResult("A mensagem que o consumidor não conseguiu gravar não foi para a fila de erro."));
        }
        finally
        {
            await ExecutarAsync(conexao, "DROP FUNCTION selecao.recusar_julgamento_de_teste() CASCADE;");
        }
    }

    private static string RecusarOJulgamentoDe(Guid processoId) => $"""
        CREATE FUNCTION selecao.recusar_julgamento_de_teste() RETURNS trigger LANGUAGE plpgsql
            AS $$ BEGIN RAISE EXCEPTION 'Recusa de teste.'; END $$;
        CREATE TRIGGER recusar_julgamento_de_teste BEFORE INSERT ON selecao.julgamentos_de_recurso
            FOR EACH ROW WHEN (NEW.processo_seletivo_id = '{processoId}') EXECUTE FUNCTION selecao.recusar_julgamento_de_teste();
        """;

    private static async Task ExecutarAsync(string cadeiaDeConexao, string sql)
    {
        await using NpgsqlConnection conexao = new(cadeiaDeConexao);
        await conexao.OpenAsync();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, sql);
    }

    private async Task PublicarAsync(RecursoApresentadoEvent mensagem)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(mensagem);
    }

    private async Task<int> NaFilaDeErroAsync(Guid recursoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.SqlQuery<int>(
            $"SELECT count(*)::int AS \"Value\" FROM wolverine.wolverine_dead_letters WHERE position(convert_to({recursoId.ToString("D")}, 'UTF8') in body) > 0")
            .SingleAsync();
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
