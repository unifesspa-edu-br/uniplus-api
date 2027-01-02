namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class PresencaNaChamadaDeTeste
{
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-de-teste");

    internal static async Task<Guid> RegistrarFaltaAsync(IServiceProvider servicos, ConvocadosDaChamadaDeTeste chamada, ConvocadoDeTeste pessoa, Guid motivo)
    {
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        AvaliacaoDaConvocacao avaliacao = await db.Set<AvaliacaoDaConvocacao>().SingleAsync(a =>
            db.Set<EncaminhamentoDaConvocacao>().Any(e => e.Id == a.EncaminhamentoId && e.ConvocacaoId == pessoa.ConvocacaoId));
        EncaminhamentoDaConvocacao encaminhamento = await db.EncaminhamentosDaConvocacao.SingleAsync(e => e.Id == avaliacao.EncaminhamentoId);
        Guid participacao = await AgendarAsync(db, chamada, pessoa, avaliacao, encaminhamento.BancaId);
        return await RegistrarAsync(servicos, participacao, 1, SituacaoDaPresenca.Falta, motivo);
    }

    internal static async Task<Guid> RegistrarAsync(IServiceProvider servicos, Guid participacao, int numero, SituacaoDaPresenca situacao, Guid? motivo = null)
    {
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        PresencaNaSessao presenca = PresencaNaSessao.Registrar(new(participacao, numero, situacao,
            motivo, numero > 1), 0,
            numero > 1 ? TextoSensivelCifrado.Reidratar([1, 2, 3]) : null, Autora, DateTimeOffset.UtcNow);
        SituacaoGuardadaDaPresenca guarda = new(servicos.GetRequiredService<IUniPlusEncryptionService>(),
            servicos.GetRequiredService<IUniPlusBlindIndexService>());
        await guarda.GuardarAsync(presenca, CancellationToken.None);
        db.Add(presenca);
        await db.SaveChangesAsync();
        return presenca.Id;
    }

    private static async Task<Guid> AgendarAsync(UniPlusDbContext db, ConvocadosDaChamadaDeTeste chamada,
        ConvocadoDeTeste pessoa, AvaliacaoDaConvocacao avaliacao, Guid bancaId)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        BancaNaChamada banca = new(chamada.Chamada.ProcessoSeletivoId, bancaId, chamada.Chamada.Id);
        SessaoPedida pedida = new(new(agora.AddDays(10), agora.AddDays(10).AddHours(1)), "Sala de teste");
        RegrasDaChamada regras = new(chamada.Chamada.VersaoConfiguracaoId, FormaDaSessao.Presencial, PrimeiroDiaPermitido.DepoisDoEnvio(agora, TimeZoneInfo.Utc),
            AgendaDasBancasNoBancoDeTeste.BancaCompletaParaConferencia(bancaId, agora));
        AgendamentoConferido conferido = SessaoAgendada.ConferirAgendamento(banca, pedida, new([new(pessoa.ConvocacaoId, null)], false),
            [new(avaliacao.Id, pessoa.ConvocacaoId, bancaId, chamada.Chamada.Id, null)], regras, [], agora).ValorEsperado();
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) = SessaoAgendada.Agendar(conferido, null, Autora);
        db.Add(sessao);
        db.AddRange(participantes);
        await db.SaveChangesAsync();
        await AgendaDasBancasNoBancoDeTeste.ComecarAsync(db, sessao.Id);
        return participantes.Single().Id;
    }
}
