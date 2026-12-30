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
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

using Wolverine;
using Wolverine.Tracking;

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
        fixture.Confirmacao.Conteudo.AvisoNoOutbox.Should().BeTrue("o envelope estava no mesmo commit da agenda quando ele falhou");
        await ConferirRollbackAsync(agenda, fixture.Confirmacao.Conteudo.Participacao);
        fixture.Transporte.AceitasPara(_endereco).Should().BeEmpty();
    }

    private async Task<AgendaPelaRotaDeTeste> PrepararAgendaAsync()
    {
        AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarNoHostAsync(fixture, fixture.Factory);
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
        confirmacao.Conteudo.AvisoNoOutbox.Should().BeTrue("a marcação e o envelope estavam na transação antes do commit");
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
        int restantes = await contexto.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM (
                SELECT body FROM wolverine.wolverine_outgoing_envelopes
                UNION ALL SELECT body FROM wolverine.wolverine_incoming_envelopes
                UNION ALL SELECT body FROM wolverine.wolverine_dead_letters
                UNION ALL SELECT body FROM wolverine_queues.wolverine_queue_selecao_aviso_da_sessao
            ) mensagens WHERE position(convert_to({participacao.ToString("D")}, 'UTF8') in body) > 0
            """).SingleAsync();
        restantes.Should().Be(0);
    }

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
