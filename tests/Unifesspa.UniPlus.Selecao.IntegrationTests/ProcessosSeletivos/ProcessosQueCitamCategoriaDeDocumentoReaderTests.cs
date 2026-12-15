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

public sealed class ProcessosQueCitamCategoriaDeDocumentoReaderTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarAsync_CategoriaJulgada_ContaSomenteProcessosNaoExcluidos()
    {
        Guid id = Guid.NewGuid();
        string publicado = $"ps-{Guid.NewGuid():N}";
        await PersistirAsync(fixture, Criar(id, publicado), publicado: true);
        await PersistirAsync(fixture, Criar(id, $"ps-{Guid.NewGuid():N}"));
        await PersistirAsync(fixture, Criar(id, $"ps-{Guid.NewGuid():N}"), excluido: true);
        await PersistirAsync(fixture, Criar(Guid.NewGuid(), $"ps-{Guid.NewGuid():N}"), publicado: true);
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.CategoriaDeDocumento, id), 1, 1, publicado);
    }

    [Fact]
    public async Task ListarAsync_CategoriaEmDuasBancasDoMesmoProcesso_ContaEIdentificaOProcessoUmaVez()
    {
        Guid id = Guid.NewGuid();
        string identificador = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = NovoProcesso(identificador);
        ConferirSucesso(processo.DefinirCronogramaFases(
            [Fase(id, Guid.NewGuid(), 1), Fase(id, Guid.NewGuid(), 2)], [], new([])));
        await PersistirAsync(fixture, processo, publicado: true);
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.CategoriaDeDocumento, id), 1, 0, identificador);
    }

    [Fact]
    public async Task ListarAsync_CategoriaRetirada_NaoContaProcesso()
    {
        Guid id = Guid.NewGuid();
        ProcessoSeletivo processo = Criar(id, $"ps-{Guid.NewGuid():N}");
        await PersistirAsync(fixture, processo);
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.CategoriaDeDocumento, id), 0, 1);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessoSeletivo salvo = await contexto.ProcessosSeletivos.Include(p => p.IdentidadesDasBancas).Include(p => p.CronogramaFases)
            .ThenInclude(f => f.BancasRequeridas).ThenInclude(b => b.CandidatosAtendidos)
            .AsSplitQuery().SingleAsync(p => p.Id == processo.Id);
        ConferirSucesso(salvo.DefinirCronogramaFases([Fase(null, salvo.CronogramaFases.Single().TipoFaseOrigemId, 1)], [], new([])));
        await contexto.SaveChangesAsync();
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.CategoriaDeDocumento, id), 0, 0);
    }

    private static ProcessoSeletivo Criar(Guid id, string identificador)
    {
        ProcessoSeletivo processo = NovoProcesso(identificador);
        ConferirSucesso(processo.DefinirCronogramaFases([Fase(id, Guid.NewGuid(), 1)], [], new([])));
        return processo;
    }

    private static FaseCronograma Fase(Guid? id, Guid tipoFaseId, int ordem) => FaseCronograma.Criar(ChaveLocal.Criar($"fase_{ordem}").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(tipoFaseId, $"ANALISE_DOCUMENTAL_{ordem}", OrigemDataFase.NaExecucao, false, false, false, false),
        new DecisoesDeCronogramaDaFase(ordem, null, null, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null),
        id.HasValue ? [BancaRequerida.Criar(ChaveLocal.Criar($"banca_{ordem}").Value!, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental),
            [CategoriaJulgada.Criar(id.Value, "RENDA", "Renda")], BancasDeTeste.Regra())] : []).Value!;

    private static void ConferirSucesso(Result resultado) =>
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(e => e.Error.Message)));
}
