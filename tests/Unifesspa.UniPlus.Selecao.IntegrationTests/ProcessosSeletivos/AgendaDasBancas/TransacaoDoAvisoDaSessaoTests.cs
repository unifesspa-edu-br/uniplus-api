namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Wolverine;
using Wolverine.Runtime;
using Wolverine.Tracking;
using Wolverine.Transports;

[Collection(AvisoDaSessaoNoPostgres.Nome)]
public sealed class TransacaoDoAvisoDaSessaoTests(AvisoDaSessaoFixture fixture)
{
    private readonly string _endereco = $"pessoa-{Guid.NewGuid():N}@example.org";

    [Fact(DisplayName = "O agendamento grava o aviso na mesma transação e o reprocessa pela fila interna sem segundo envio")]
    public async Task Agendar_ConfirmaSessaoEAviso_ReentregaSemDuplicar()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAgendaAsync();
        ConvocacaoDaChamada convocacao = await ConvocarComEmailAsync(agenda, _endereco);
        fixture.Confirmacao.Armar(agenda.Banca.BancaId, falhar: false);

        ITrackedSession primeira = await RastrearAgendamentoAsync(agenda, convocacao.Id);

        SessaoDoParticipanteDefinidaEvent evento = AvisoPublicado(primeira, fixture.Confirmacao);
        EnviarEmail email = fixture.Transporte.AceitasPara(_endereco).Should().ContainSingle().Subject;
        await ConferirReentregaAsync(agenda.Servicos, evento, email.MensagemId);
        fixture.Transporte.AceitasPara(_endereco).Should().ContainSingle().Which.Destinatario.Should().Be(_endereco);
    }

    [Fact(DisplayName = "Falhar no commit desfaz a sessão e o aviso que estavam na mesma transação")]
    public async Task Agendar_FalhaNoCommit_DesfazSessaoEAviso()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAgendaAsync();
        ConvocacaoDaChamada convocacao = await ConvocarComEmailAsync(agenda, _endereco);
        fixture.Confirmacao.Armar(agenda.Banca.BancaId, falhar: true);

        using HttpResponseMessage resposta = await agenda.GravarAsync(AgendaPelaRotaDeTeste.Sessoes, agenda.PedidoDeSessao(convocacao.Id));

        resposta.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        fixture.Confirmacao.Conteudo.EnvelopeNoOutbox.Should().NotBeNull("o envelope estava no mesmo commit da agenda quando ele falhou");
        await ConferirRollbackAsync(agenda, fixture.Confirmacao.Conteudo.Participacao);
        fixture.Transporte.AceitasPara(_endereco).Should().BeEmpty();
    }

    [Fact(DisplayName = "Falhar no commit da remarcação preserva a sessão e o aviso anterior")]
    public async Task RemarcarEntrevista_FalhaNoCommit_PreservaSessaoEEnvelopeAnterior()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAgendaAsync(porVideoconferencia: true);
        ConvocacaoDaChamada convocacao = await ConvocarComEmailAsync(agenda, _endereco);
        IListeningAgent agente = AgenteDoAviso(agenda.Servicos);
        try
        {
            await agente.StopAndDrainAsync();
            await ConferirFalhaNaRemarcacaoAsync(agenda, convocacao.Id);
        }
        finally
        {
            if (agente.Status != ListeningStatus.Accepting) await agente.StartAsync();
        }
    }

    private async Task ConferirFalhaNaRemarcacaoAsync(AgendaPelaRotaDeTeste agenda, Guid convocacaoId)
    {
        Guid sessaoId = await agenda.AgendarAsync(convocacaoId, porVideoconferencia: true);
        UniPlusDbContext contexto = agenda.Cenario.Contexto;
        EntrevistaGravada anterior = await LerEntrevistaAsync(contexto, sessaoId);
        Guid avisoAnterior = await AguardarAvisoNaFilaAsync(contexto, anterior.Participacao);
        fixture.Confirmacao.Armar(agenda.Banca.BancaId, falhar: true, versao: anterior.Versao + 1);

        using HttpResponseMessage resposta = await RemarcarAsync(agenda, sessaoId, anterior);

        resposta.StatusCode.Should().Be(HttpStatusCode.InternalServerError, await resposta.Content.ReadAsStringAsync());
        ConferirNovoEnvelopeNaTransacao(anterior.Participacao, avisoAnterior);
        await ConferirEntrevistaEAvisoAnterioresAsync(contexto, sessaoId, anterior, avisoAnterior);
    }

    private static async Task ConferirEntrevistaEAvisoAnterioresAsync(
        UniPlusDbContext contexto, Guid sessaoId, EntrevistaGravada anterior, Guid avisoAnterior)
    {
        (await LerEntrevistaAsync(contexto, sessaoId)).Should().Be(anterior);
        (await AvisosNaFila(contexto, anterior.Participacao).ToListAsync()).Should().Equal(avisoAnterior);
        (await EnvelopesDaParticipacaoAsync(contexto, anterior.Participacao)).Should().Equal(avisoAnterior);
    }

    private void ConferirNovoEnvelopeNaTransacao(Guid participacao, Guid avisoAnterior)
    {
        (Guid observada, Guid? novo) = fixture.Confirmacao.Conteudo;
        observada.Should().Be(participacao);
        novo.Should().NotBeNull("a remarcação colocou um aviso no outbox antes da falha do commit");
        novo.Should().NotBe(avisoAnterior);
    }

    private static Task<HttpResponseMessage> RemarcarAsync(AgendaPelaRotaDeTeste agenda, Guid sessaoId, EntrevistaGravada anterior) =>
        agenda.GravarAsync($"{AgendaPelaRotaDeTeste.Sessoes}/{sessaoId}/alteracoes",
            new { inicio = anterior.Inicio.AddDays(1), termino = anterior.Termino.AddDays(1) }, SessaoAgendada.ETagDaVersao(anterior.Versao));

    private static Task<EntrevistaGravada> LerEntrevistaAsync(UniPlusDbContext contexto, Guid sessaoId) =>
        (from sessao in contexto.SessoesDaBanca.AsNoTracking()
         join participacao in ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao) on sessao.Id equals participacao.SessaoId
         where sessao.Id == sessaoId
         select new EntrevistaGravada(sessao.IniciaEm, sessao.TerminaEm, sessao.VersaoDaSessao, sessao.NumeroDoAviso,
             sessao.NumeroDaRemarcacao, participacao.Id)).SingleAsync();

    private static IListeningAgent AgenteDoAviso(IServiceProvider servicos) =>
        servicos.GetRequiredService<IWolverineRuntime>().Endpoints.FindListeningAgent(new Uri("postgresql://selecao_aviso_da_sessao/"))
        ?? throw new InvalidOperationException("O consumidor da fila do aviso da sessão não foi encontrado.");

    private static async Task<Guid> AguardarAvisoNaFilaAsync(UniPlusDbContext contexto, Guid participacao)
    {
        IQueryable<Guid> fila = AvisosNaFila(contexto, participacao);
        await EsperaPorCondicao.AguardarAsync(ct => fila.AnyAsync(ct), TimeSpan.FromSeconds(30),
            () => Task.FromResult("O envelope do agendamento anterior não chegou à fila."));
        return await fila.SingleAsync();
    }

    private static IQueryable<Guid> AvisosNaFila(UniPlusDbContext contexto, Guid participacao) =>
        contexto.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM wolverine_queues.wolverine_queue_selecao_aviso_da_sessao
            WHERE position(convert_to({participacao.ToString("D")}, 'UTF8') in body) > 0
            """);

    private async Task<AgendaPelaRotaDeTeste> PrepararAgendaAsync(bool porVideoconferencia = false)
    {
        AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarNoHostAsync(fixture, fixture.Factory, porVideoconferencia);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        return agenda;
    }

    private Task<ITrackedSession> RastrearAgendamentoAsync(AgendaPelaRotaDeTeste agenda, Guid convocacao) =>
        agenda.Servicos.GetRequiredService<IHost>().TrackActivity().IncludeExternalTransports()
            .Timeout(TimeSpan.FromSeconds(60)).ExecuteAndWaitAsync(async Task (IMessageContext _) =>
            {
                await agenda.AgendarAsync(convocacao);
                await fixture.Transporte.AguardarPrimeiraAsync(_endereco);
            });

    private static SessaoDoParticipanteDefinidaEvent AvisoPublicado(ITrackedSession sessao, ConfirmacaoDoAvisoDaSessao confirmacao)
    {
        confirmacao.Conteudo.EnvelopeNoOutbox.Should().NotBeNull("a marcação e o envelope estavam na transação antes do commit");
        return sessao.Executed.MessagesOf<SessaoDoParticipanteDefinidaEvent>()
            .Should().ContainSingle(aviso => aviso.ParticipacaoId == confirmacao.Conteudo.Participacao).Subject;
    }

    private static async Task ConferirReentregaAsync(IServiceProvider servicos, SessaoDoParticipanteDefinidaEvent evento, Guid pedido)
    {
        AvisoReentregue consumido = new(evento);
        ITrackedSession reentrega = await servicos.GetRequiredService<IHost>().TrackActivity().IncludeExternalTransports()
            .Timeout(TimeSpan.FromSeconds(45)).WaitForCondition(consumido)
            .ExecuteAndWaitAsync(bus => bus.PublishAsync(evento).AsTask());
        consumido.IsCompleted().Should().BeTrue("um novo envelope precisa executar o consumidor pela fila PostgreSQL");
        reentrega.Sent.MessagesOf<EntregarEmail>().Should().NotContain(email => email.Referencia == pedido);
        reentrega.Sent.MessagesOf<EntregarEmail>().Should().NotContain(email => email.Finalidade == "selecao.sessao-agendada");
    }

    private static async Task ConferirRollbackAsync(AgendaPelaRotaDeTeste agenda, Guid participacao)
    {
        UniPlusDbContext contexto = agenda.Cenario.Contexto;
        (await contexto.SessoesDaBanca.AnyAsync(sessao => sessao.BancaId == agenda.Banca.BancaId)).Should().BeFalse();
        (await EnvelopesDaParticipacaoAsync(contexto, participacao)).Should().BeEmpty();
    }

    private static Task<List<Guid>> EnvelopesDaParticipacaoAsync(UniPlusDbContext contexto, Guid participacao) =>
        contexto.Database.SqlQuery<Guid>($"""
            SELECT DISTINCT id AS "Value" FROM (
                SELECT id, body FROM wolverine.wolverine_outgoing_envelopes
                UNION ALL SELECT id, body FROM wolverine.wolverine_incoming_envelopes
                UNION ALL SELECT id, body FROM wolverine.wolverine_dead_letters
                UNION ALL SELECT id, body FROM wolverine_queues.wolverine_queue_selecao_aviso_da_sessao
                UNION ALL SELECT id, body FROM wolverine_queues.wolverine_queue_selecao_aviso_da_sessao_scheduled
            ) mensagens WHERE position(convert_to({participacao.ToString("D")}, 'UTF8') in body) > 0
            """).ToListAsync();

    private static async Task<ConvocacaoDaChamada> ConvocarComEmailAsync(AgendaPelaRotaDeTeste agenda, string endereco)
    {
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        PreenchimentoDoFormularioRecord preenchimento = PreenchimentoDaInscricao(convocacao.InscricaoId, agenda.Cenario.VersaoId);
        agenda.Cenario.Contexto.AddRange(preenchimento, RespostaDeEmail(preenchimento, endereco));
        await agenda.Cenario.Contexto.SaveChangesAsync();
        return convocacao;
    }

    private static PreenchimentoDoFormularioRecord PreenchimentoDaInscricao(Guid inscricaoId, Guid versaoId) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricaoId,
        FormularioCodigo = "INSCRICAO",
        FaseChave = "INSCRICAO",
        VersaoConfiguracaoId = versaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = DateTimeOffset.UnixEpoch,
    };

    private static RespostaDaInscricaoRecord RespostaDeEmail(PreenchimentoDoFormularioRecord preenchimento, string endereco) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = preenchimento.InscricaoId,
        PreenchimentoId = preenchimento.Id,
        DadoCodigo = ConjuntoBasicoDaInscricao.Email,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
        ValorTexto = endereco,
    };

    private sealed record EntrevistaGravada(
        DateTimeOffset Inicio, DateTimeOffset Termino, int Versao, int NumeroDoAviso, int NumeroDaRemarcacao, Guid Participacao);

    private sealed class AvisoReentregue(SessaoDoParticipanteDefinidaEvent original) : ITrackedCondition
    {
        private volatile bool _consumido;

        public void Record(EnvelopeRecord record)
        {
            if (record.MessageEventType == MessageEventType.MessageSucceeded
                && record.Envelope?.Message is SessaoDoParticipanteDefinidaEvent aviso
                && aviso.ParticipacaoId == original.ParticipacaoId && aviso.NumeroDoAviso == original.NumeroDoAviso)
            {
                _consumido = true;
            }
        }

        public bool IsCompleted() => _consumido;
    }
}
