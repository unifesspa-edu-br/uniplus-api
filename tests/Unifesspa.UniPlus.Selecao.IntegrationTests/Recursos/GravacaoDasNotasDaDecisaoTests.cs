namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Wolverine;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class GravacaoDasNotasDaDecisaoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task Adicionar_DecisaoComNota_GravaCorrecaoEOrigem()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await using CascadingApiFactory fabrica = new(fixture.ConnectionString);
        await using AsyncServiceScope escopo = fabrica.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid decisao = await AcrescentarNotaAsync(contexto, cenario);
        Guid etapa = Guid.NewGuid();
        ILeitorDasCorrecoesDoRecurso leitor = escopo.ServiceProvider.GetRequiredService<ILeitorDasCorrecoesDoRecurso>();
        (await leitor.ContarPorAplicarAsync(cenario.Identificadores["processo"], default)).Should().Be(1);
        INotasDaDecisaoDeRecurso repositorio = escopo.ServiceProvider.GetRequiredService<INotasDaDecisaoDeRecurso>();
        repositorio.Adicionar(CriarNotas(decisao, cenario.Identificadores["inscricao"], etapa), DecisaoComNotaProcessada.Registrar(decisao));
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
        await ConferirGravacaoAsync(fabrica, cenario, decisao, etapa);
    }

    [Fact]
    public async Task InvokeAsync_JulgamentoInexistente_RecusaComMensagem()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await using CascadingApiFactory fabrica = new(fixture.ConnectionString);
        await using AsyncServiceScope escopo = fabrica.Services.CreateAsyncScope();
        IMessageBus bus = escopo.ServiceProvider.GetRequiredService<IMessageBus>();
        DecisaoDeRecursoSobreNotaEvent evento = new(cenario.Identificadores["processo"], Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        Func<Task> invocar = () => bus.InvokeAsync(evento);
        await invocar.Should().ThrowAsync<InvalidOperationException>().WithMessage("Julgamento de recurso não encontrado.");
    }

    private static async Task<Guid> AcrescentarNotaAsync(UniPlusDbContext contexto, CenarioDoJulgamentoGravado cenario)
    {
        Guid julgamento = cenario.Identificadores["julgamento"];
        Guid decisao = await contexto.Set<DecisaoDeRecurso>().Where(d => d.JulgamentoId == julgamento).Select(d => d.Id).SingleAsync();
        AreaDaAvaliacao area = new(AreaDoEnem.Todas[0], 700m, SituacaoDaProvaNoEnem.Presente);
        contexto.Set<NotaDaProposta>().Add(NotaDaProposta.Criar(cenario.Identificadores["proposta"], "2025", area));
        await contexto.SaveChangesAsync();
        return decisao;
    }

    private static NotasDaDecisaoDeRecurso CriarNotas(Guid decisao, Guid inscricao, Guid etapa)
    {
        AreaDaAvaliacao[] areas = [.. AreaDoEnem.Todas.Select(a => new AreaDaAvaliacao(a, 700m, SituacaoDaProvaNoEnem.Presente))];
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(null, null, areas, pesos, false);
        AvaliacaoDaEtapa avaliacao = AvaliacaoDaEtapa.RegistrarPorDecisaoDeRecurso(decisao, "2025", inscricao, etapa, Guid.NewGuid(), "GRUPO", resultado);
        LancamentoDeNota lancamento = LancamentoDeNota.RegistrarPorDecisaoDeRecurso(decisao, "2025", inscricao, etapa,
            areas[0].AreaCodigo, areas[0].Nota, areas[0].Situacao);
        return new([avaliacao], [lancamento]);
    }

    private static async Task ConferirGravacaoAsync(CascadingApiFactory fabrica, CenarioDoJulgamentoGravado cenario, Guid decisao, Guid etapa)
    {
        await using AsyncServiceScope escopo = fabrica.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        (await servicos.GetRequiredService<ILeitorDasCorrecoesDoRecurso>()
            .ContarPorAplicarAsync(cenario.Identificadores["processo"], default)).Should().Be(0);
        (await servicos.GetRequiredService<INotasDaDecisaoDeRecurso>().JaProcessadaAsync(decisao, default)).Should().BeTrue();
        IReadOnlyList<LancamentoVigente> notas = await servicos.GetRequiredService<ILancamentosDeNotaReader>()
            .ListarVigentesAsync(etapa, [cenario.Identificadores["inscricao"]]);
        notas.Should().ContainSingle().Which.Should().Match<LancamentoVigente>(n => n.Nota == 700m && n.EdicaoCodigo == "2025" && n.ItemCodigo == AreaDoEnem.Todas[0]);
        UniPlusDbContext contexto = servicos.GetRequiredService<UniPlusDbContext>();
        var avaliacao = await contexto.Set<AvaliacaoDaEtapa>().AsNoTracking().Where(a => a.DecisaoId == decisao)
            .Select(a => new { a.DecisaoId, Ordem = EF.Property<long>(a, "OrdemDeRegistro") }).SingleAsync();
        avaliacao.DecisaoId.Should().Be(decisao);
        avaliacao.Ordem.Should().BeGreaterThan(0);
    }
}
