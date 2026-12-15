namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDosProcessosQueCitamCadastro;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ProcessosQueCitamCadastroReaderTests;

public sealed class ProcessosQueCitamTipoDeBancaReaderTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ListarAsync_BancaNaFaseOuEtapa_ContaProcessoUmaVez(bool fase, bool etapa)
    {
        Guid id = Guid.NewGuid();
        string publicado = $"ps-{Guid.NewGuid():N}";
        await PersistirAsync(fixture, Criar(id, publicado, fase, etapa), publicado: true);
        await PersistirAsync(fixture, Criar(id, $"ps-{Guid.NewGuid():N}", fase, etapa));
        await PersistirAsync(fixture, Criar(id, $"ps-{Guid.NewGuid():N}", fase, etapa), excluido: true);
        await PersistirAsync(fixture, Criar(Guid.NewGuid(), $"ps-{Guid.NewGuid():N}", fase, etapa), publicado: true);
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.TipoDeBanca, id), 1, 1, publicado);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ListarAsync_BancaRetirada_NaoContaProcesso(bool fase, bool etapa)
    {
        Guid id = Guid.NewGuid();
        ProcessoSeletivo processo = Criar(id, $"ps-{Guid.NewGuid():N}", fase, etapa);
        await PersistirAsync(fixture, processo);
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.TipoDeBanca, id), 0, 1);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessoSeletivo salvo = await contexto.ProcessosSeletivos.Include(p => p.IdentidadesDasBancas).Include(p => p.CronogramaFases).ThenInclude(f => f.BancasRequeridas)
            .Include(p => p.Etapas).ThenInclude(e => e.Bancas).AsSplitQuery().SingleAsync(p => p.Id == processo.Id);
        if (fase) ConferirSucesso(salvo.DefinirCronogramaFases([Fase(null, salvo.CronogramaFases.Single().TipoFaseOrigemId)], [], new([])));
        if (etapa) ConferirSucesso(salvo.DefinirEtapas([], new([])));
        await contexto.SaveChangesAsync();
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.TipoDeBanca, id), 0, 0);
    }

    private static ProcessoSeletivo Criar(Guid id, string identificador, bool fase, bool etapa)
    {
        ProcessoSeletivo processo = NovoProcesso(identificador);
        if (fase) ConferirSucesso(processo.DefinirCronogramaFases([Fase(id, Guid.NewGuid())], [], new([])));
        if (etapa) ConferirSucesso(processo.DefinirEtapas([Etapa(id)], new([])));
        return processo;
    }

    private static FaseCronograma Fase(Guid? id, Guid tipoFaseId) => FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(tipoFaseId, "ANALISE_DOCUMENTAL", OrigemDataFase.NaExecucao, false, false, false, false),
        new DecisoesDeCronogramaDaFase(1, null, null, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null),
        id.HasValue ? [BancaRequerida.Criar(ChaveLocal.Criar("banca").Value!, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista, id), [], BancasDeTeste.Regra())] : []).Value!;

    private static void ConferirSucesso(Result resultado) =>
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(e => e.Error.Message)));

    private static EtapaProcesso Etapa(Guid id)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa("Prova de títulos", CaraterEtapa.Classificatoria, TipoEtapaSnapshot.Criar(Guid.NewGuid(), "PROVA_TITULOS", "Prova de títulos", true, true, false, exigeCorrecaoIndependente: false).Value!, 1, null),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, null, null, null, null, null)).Value!;
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("banca_etapa").Value!, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista, id), BancasDeTeste.Regra())]);
        return etapa;
    }
}
