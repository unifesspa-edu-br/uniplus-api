namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

internal static class RecursoSobreNotaParaPublicacao
{
    internal static async Task<DecisaoDeRecursoSobreNotaEvent> DecidirAsync(CascadingFixture fixture,
        WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid preliminar, SentidoDoMotivo sentido)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        RecursoApresentado apresentado = await ApresentarAsync(escopo.ServiceProvider, cenario, preliminar);
        NotaInformadaNaProposta[] notas = [.. AreaDoEnem.Todas.Select(area => new NotaInformadaNaProposta(
            ProcessoDoEnemPublicadoDeTeste.Edicao, area, 900m, SituacaoDaProvaNoEnem.Presente))];
        JulgamentoDeRecurso julgamento = await DecisaoDeRecursoSobreNotaDeTeste.MontarAsync(
            fixture, host, cenario, apresentado.InscricaoId, notas, sentido, apresentado: apresentado);
        return await DecisaoDeRecursoSobreNotaDeTeste.GravarAsync(escopo.ServiceProvider, julgamento);
    }

    internal static async Task<RecursoApresentado> ApresentarAsync(IServiceProvider servicos, Cenario cenario, Guid preliminar, bool prazoExistente = false)
    {
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        PrazoDeRecurso prazo = prazoExistente
            ? await db.PrazosDeRecurso.SingleAsync(p => p.AtoId == preliminar)
            : await GravacaoDosJulgamentosNaPublicacaoEndpointTests.GravarPrazoAsync(db, cenario.Processo.ProcessoId, preliminar);
        Guid inscricao = cenario.Inscricoes[1];
        string numero = (await db.Inscricoes.AsNoTracking().SingleAsync(i => i.Id == inscricao)).NumeroInscricao!;
        Guid comprovante = await db.ComprovantesInscricao.Where(c => c.InscricaoId == inscricao).Select(c => c.Id).SingleAsync();
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaFase(FaseDoResultadoDeTeste.Fase.TipoFaseOrigemId),
            TipoMotivoDeDecisao.Classificacao, alvo: null, chamadaId: null);
        RecursoApresentado apresentado = RecursoApresentado.Criar(prazo, new(inscricao, numero, comprovante),
            CenarioDoRecursoGravado.Envio(CenarioDoRecursoGravado.Texto, contestada), prazo.InicioDaAdmissao);
        await new RecursosApresentadosRepository(db, servicos.GetRequiredService<IUniPlusEncryptionService>(),
            servicos.GetRequiredService<IUniPlusBlindIndexService>()).AdicionarAsync(apresentado);
        await db.SaveChangesAsync();
        return apresentado;
    }
}
