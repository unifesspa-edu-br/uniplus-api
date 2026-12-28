namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PropostaComLinhasDoInepEliminadasTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A proposta de nota é recusada quando o edital elimina todas as linhas do INEP no único curso")]
    public async Task Propor_TodasAsLinhasEliminadas_RecusaSemGravar()
    {
        ApoioDoCalculoPelaRota apoio = new(fixture);
        Cenario cenario = await apoio.PrepararComLinhasDoInepEliminadasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        JulgamentoDeRecurso julgamento = await PrepararJulgamentoAsync(servicos, cenario);
        Result<PropostaDoJulgamento> proposta = await ProporNotaAsync(servicos, julgamento);
        proposta.IsFailure.Should().BeTrue();
        proposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().ContainSingle()
            .Which.Should().Be(("notas", "uniplus.selecao.recurso.linhas_eliminadas_no_curso"));
        await ConferirAusenciaDeRegistrosAsync(servicos, julgamento);
    }

    private static async Task<JulgamentoDeRecurso> PrepararJulgamentoAsync(IServiceProvider servicos, Cenario cenario)
    {
        Guid processo = cenario.Processo.ProcessoId;
        Guid inscricao = cenario.Inscricoes.Values.Single();
        AtoAutorizadoDaBanca ato = await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(servicos, processo);
        DecisaoContestada contestada = DecisaoContestada.Criar(
            LugarDaDecisao.DaFase(FaseDoResultadoDeTeste.Fase.TipoFaseOrigemId), TipoMotivoDeDecisao.Classificacao, alvo: null, chamadaId: null);
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(processo, inscricao, contestada, DateTimeOffset.UtcNow);
        julgamento.Encaminhar(ato.Vinculos.BancaId, ato.VersaoConfiguracaoId, DateTimeOffset.UtcNow).ValorEsperado();
        await servicos.GetRequiredService<IJulgamentosDeRecurso>().AdicionarAsync(julgamento);
        await servicos.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return julgamento;
    }

    private static async Task<Result<PropostaDoJulgamento>> ProporNotaAsync(IServiceProvider servicos, JulgamentoDeRecurso julgamento)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        Guid banca = julgamento.Encaminhamentos[^1].BancaId;
        DesignacaoNaBanca[] lugares = await banco.Set<DesignacaoNaBanca>().AsNoTracking().Where(d => d.BancaId == banca).ToArrayAsync();
        AtuacaoNoJulgamento presidente = DecisaoDeRecursoSobreNotaDeTeste.Atuacao(lugares, FuncaoNaBanca.Presidencia, agora);
        ContextoDasNotasDaProposta contexto = (await servicos.GetRequiredService<LeituraDoContextoDasNotas>()
            .LerAsync(julgamento.ProcessoSeletivoId, julgamento.InscricaoId, agora, default)).ValorEsperado();
        NotaInformadaNaProposta nota = new(ProcessoDoEnemPublicadoDeTeste.Edicao, AreaDoEnem.Todas[0], 900m, SituacaoDaProvaNoEnem.Presente);
        return julgamento.Propor(presidente, new([nota]), contexto);
    }

    private static async Task ConferirAusenciaDeRegistrosAsync(IServiceProvider servicos, JulgamentoDeRecurso julgamento)
    {
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        (await banco.Set<PropostaDoJulgamento>().CountAsync(p => p.JulgamentoId == julgamento.Id)).Should().Be(0);
        (await banco.Set<DecisaoDeRecurso>().CountAsync(d => d.JulgamentoId == julgamento.Id)).Should().Be(0);
        (await banco.Set<AvaliacaoDaEtapa>().CountAsync(a => a.InscricaoId == julgamento.InscricaoId && a.DecisaoId != null)).Should().Be(0);
        (await banco.Set<LancamentoDeNota>().CountAsync(n => n.InscricaoId == julgamento.InscricaoId && n.TipoDeOrigem == TipoDeOrigemDoLancamento.DecisaoDeRecurso)).Should().Be(0);
    }
}
