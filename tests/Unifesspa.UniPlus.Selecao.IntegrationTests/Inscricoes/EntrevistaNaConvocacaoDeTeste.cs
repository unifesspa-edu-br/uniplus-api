namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Wolverine;
using Wolverine.Runtime;
using Wolverine.Transports;

using ICommandBus = Unifesspa.UniPlus.Application.Abstractions.Messaging.ICommandBus;

internal static class EntrevistaNaConvocacaoDeTeste
{
    private static readonly Uri FilaDoEncaminhamento = new("postgresql://selecao_encaminhamento_as_bancas/");

    /// <summary>
    /// O consumidor do host da fixture, que usa o relógio real, em que os horários do teste já passaram. Com ele parado, quem consome
    /// é o host da candidata.
    /// </summary>
    internal static IListeningAgent ConsumidorDoEncaminhamento(CascadingFixture fixture) =>
        fixture.Factory.Services.GetRequiredService<IWolverineRuntime>().Endpoints.FindListeningAgent(FilaDoEncaminhamento)
            ?? throw new InvalidOperationException("O consumidor do encaminhamento às bancas não foi encontrado.");

    internal static async Task EncaminharDeNovoAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        await using AsyncServiceScope escopo = candidata.Host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync(new EncaminharConvocacaoAsBancas(candidata.Processo.Id, candidata.InscricaoId, convocacao));
    }

    internal static async Task ConferirPendenciasAsync(CandidataInscritaDeTeste candidata)
    {
        Guid? ultima = null;
        do
        {
            await using AsyncServiceScope escopo = candidata.Host.Services.CreateAsyncScope();
            ultima = (await escopo.ServiceProvider.GetRequiredService<ICommandBus>()
                .Send(new ConferirEncaminhamentosPendentesCommand(ultima))).UltimaConvocacaoId;
        }
        while (ultima is not null);
    }

    internal static Task<int> ContarAvisosAsync(CandidataInscritaDeTeste candidata, Guid participacao) => candidata.ConsultarAsync(db =>
        db.Database.SqlQuery<int>($"""
            SELECT count(DISTINCT id)::int AS "Value" FROM (
                SELECT id, body FROM wolverine.wolverine_outgoing_envelopes
                UNION ALL SELECT id, body FROM wolverine.wolverine_incoming_envelopes
                UNION ALL SELECT id, body FROM wolverine.wolverine_dead_letters
                UNION ALL SELECT id, body FROM wolverine_queues.wolverine_queue_selecao_aviso_da_sessao
                UNION ALL SELECT id, body FROM wolverine_queues.wolverine_queue_selecao_aviso_da_sessao_scheduled
            ) mensagens WHERE position(convert_to({participacao.ToString("D")}, 'UTF8') in body) > 0
            """).SingleAsync());

    internal static ProcessoSeletivo ProcessoComEntrevista()
    {
        ProcessoSeletivo processo = ProcessoComBancasNaHabilitacaoDeTeste.Montar("Entrevista", quantasBancas: 1);
        Guid id = ProcessoComBancasNaHabilitacaoDeTeste.Bancas(processo)[0];
        BancaDaEtapa banca = processo.Etapas.SelectMany(static e => e.Bancas).Single(b => b.Id == id);
        SessaoDaBanca sessao = SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "https://salas.example.org/banca", "banca").Value
            ?? throw new InvalidOperationException("A sessão deve ser válida.");
        banca.DeclararSessaoELiberacao(sessao, null);
        return processo;
    }

    internal static async Task AbrirHorarioAsync(CandidataInscritaDeTeste candidata, Guid banca)
    {
        await CadastrarHorarioAsync(candidata, banca);
        await DefinirDuracaoAsync(candidata, banca);
    }

    private static Task<int> CadastrarHorarioAsync(CandidataInscritaDeTeste candidata, Guid banca) => candidata.ConsultarAsync(async db =>
    {
        DateTimeOffset inicio = new(2026, 2, 11, 12, 0, 0, TimeSpan.Zero);
        PessoaDaBanca autora = new("emissor", "unidade");
        IdentidadeDaBanca identidade = await db.Set<IdentidadeDaBanca>().SingleAsync(b => b.Id == banca);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(identidade);
        cadastro.Alterar(new DadosDoCadastroDaBanca("Banca", null, [new(1, inicio, inicio.AddHours(2))]), autora, inicio.AddDays(-7))
            .IsSuccess.Should().BeTrue();
        db.CadastrosDasBancas.Add(cadastro);
        return await db.SaveChangesAsync();
    });

    internal static Task<int> DefinirDuracaoAsync(CandidataInscritaDeTeste candidata, Guid banca) => candidata.ConsultarAsync(async db =>
    {
        DateTimeOffset inicio = new(2026, 2, 11, 12, 0, 0, TimeSpan.Zero);
        PessoaDaBanca autora = new("emissor", "unidade");
        ParametrosDaEntrevista parametros = ParametrosDaEntrevista.Conferir(30, null, null, null, null).Value
            ?? throw new InvalidOperationException("Os parâmetros devem ser válidos.");
        db.DefinicoesDosParametrosDaEntrevista.Add(DefinicaoDosParametrosDaEntrevista.Registrar(
            candidata.Processo.Id, banca, null, parametros, autora, inicio.AddDays(-7)));
        return await db.SaveChangesAsync();
    });
}
