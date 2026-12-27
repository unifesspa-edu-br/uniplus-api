namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

internal static class DecisaoDeRecursoSobreNotaDeTeste
{
    internal static async Task<JulgamentoDeRecurso> MontarAsync(CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> host,
        Cenario cenario, Guid inscricao, IReadOnlyList<NotaInformadaNaProposta> notas, SentidoDoMotivo sentido,
        JulgamentoDeRecurso? anterior = null, RecursoApresentado? apresentado = null)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        Guid processo = cenario.Processo.ProcessoId;
        AtoAutorizadoDaBanca ato = await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(servicos, processo);
        DesignacaoNaBanca[] lugares = await LugaresAsync(fixture, servicos, processo, ato.Vinculos.BancaId);
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        ContextoDasNotasDaProposta contexto = (await servicos.GetRequiredService<LeituraDoContextoDasNotas>()
            .LerAsync(processo, inscricao, agora, default)).ValorEsperado();
        MotivoDeDecisao motivo = await GravarMotivoAsync(servicos, sentido);
        DecisaoContestada contestada = apresentado?.Decisoes[0].Decisao ?? DecisaoContestada.Criar(
            LugarDaDecisao.DaFase(FaseDoResultadoDeTeste.Fase.TipoFaseOrigemId), TipoMotivoDeDecisao.Classificacao, alvo: null, chamadaId: null);
        JulgamentoDeRecurso julgamento = anterior?.AbrirSeguinte(agora) ?? JulgamentoDeRecurso.Abrir(processo, inscricao, contestada, agora);
        if (apresentado is not null) julgamento.Receber(apresentado.Decisoes[0]);
        return Decidir(julgamento, ato, lugares, agora, new(notas), contexto, motivo);
    }

    private static async Task<MotivoDeDecisao> GravarMotivoAsync(IServiceProvider servicos, SentidoDoMotivo sentido)
    {
        MotivoDeDecisao motivo = MotivoFicticioDeTeste.Novo(TipoMotivoDeDecisao.Classificacao, sentido);
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        db.Add(motivo);
        await db.SaveChangesAsync();
        return motivo;
    }

    private static async Task<DesignacaoNaBanca[]> LugaresAsync(CascadingFixture fixture, IServiceProvider servicos, Guid processo, Guid banca)
    {
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        List<DesignacaoNaBanca> lugares = await db.Set<DesignacaoNaBanca>().AsNoTracking().Where(d => d.BancaId == banca).ToListAsync();
        foreach (FuncaoNaBanca funcao in new[] { FuncaoNaBanca.VicePresidencia, FuncaoNaBanca.Integrante })
        {
            if (lugares.Any(d => d.FuncaoNaBanca == funcao && d.RevogadaEm == null)) continue;
            lugares.Add(await ProcessoDoEnemPublicadoDeTeste.DesignarAsync(fixture, processo,
                new("emissor-ficticio", $"conta-{Guid.NewGuid():N}"), funcao));
        }
        return [.. lugares];
    }

    private static JulgamentoDeRecurso Decidir(JulgamentoDeRecurso julgamento, AtoAutorizadoDaBanca ato, DesignacaoNaBanca[] lugares,
        DateTimeOffset agora, PedidoDeProposta notas, ContextoDasNotasDaProposta contexto, MotivoDeDecisao motivo)
    {
        julgamento.Encaminhar(ato.Vinculos.BancaId, ato.VersaoConfiguracaoId, agora).ValorEsperado();
        AtuacaoNoJulgamento presidente = Atuacao(lugares, FuncaoNaBanca.Presidencia, agora);
        AtuacaoNoJulgamento integrante = Atuacao(lugares, FuncaoNaBanca.Integrante, agora);
        julgamento.Propor(presidente, notas, contexto).ValorEsperado();
        julgamento.Votar(presidente, julgamento.PropostaAtual!.Id, motivo.Sentido).ValorEsperado();
        julgamento.Votar(integrante, julgamento.PropostaAtual.Id, motivo.Sentido).ValorEsperado();
        julgamento.Encerrar(presidente, julgamento.PropostaAtual.Id).ValorEsperado();
        julgamento.Decidir(presidente, new(julgamento.PropostaAtual.Id, motivo.Id, "Justificativa fictícia.", []),
            new([MotivoFicticioDeTeste.EscolhidoPara(julgamento, motivo)], false), CenarioDoJulgamentoEmCurso.JustificativaCifrada).ValorEsperado();
        return julgamento;
    }

    internal static AtuacaoNoJulgamento Atuacao(DesignacaoNaBanca[] lugares, FuncaoNaBanca funcao, DateTimeOffset agora)
    {
        DesignacaoNaBanca pessoa = lugares.Single(d => d.FuncaoNaBanca == funcao && d.RevogadaEm == null);
        ComposicaoDaBanca composicao = new(pessoa.BancaId, lugares, []);
        return new(new(pessoa.Pessoa, LugaresDaBanca.Em(composicao, agora), CenarioDoJulgamentoEmCurso.Regra(), agora),
            new(agora.AddMinutes(-1), 0));
    }

    internal static async Task<DecisaoDeRecursoSobreNotaEvent> GravarAsync(IServiceProvider servicos, JulgamentoDeRecurso julgamento)
    {
        await servicos.GetRequiredService<IJulgamentosDeRecurso>().AdicionarAsync(julgamento);
        await servicos.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return new(julgamento.ProcessoSeletivoId, julgamento.Id, julgamento.Decisao!.Id, julgamento.Decisao.DecididaEm);
    }

    internal static async Task ProcessarAsync(WebApplicationFactory<HostAssemblyMarker> host, DecisaoDeRecursoSobreNotaEvent evento)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(evento);
    }
}
