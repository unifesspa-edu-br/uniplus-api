namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class CenarioDeDesignacaoEmBanca
{
    internal static DesignacaoNaBanca NovaDesignacao(Guid banca, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante,
        PessoaDaBanca? pessoa = null, DateTimeOffset? inicio = null, DateTimeOffset? fim = null) =>
        DesignacaoNaBanca.Criar(banca, pessoa ?? new PessoaDaBanca("emissor", "conta-teste"),
            TitularidadeNaBanca.Titular, funcao, inicio ?? DateTimeOffset.UtcNow, fim);

    internal static BancaRequerida BancaRequerida(ProcessoSeletivo processo) => processo.CronogramaFases.Single().BancasRequeridas.Single();

    internal static Guid Banca(ProcessoSeletivo processo) => BancaRequerida(processo).Id;

    internal static async Task RetirarBancaAsync(UniPlusDbContext contexto, Guid banca)
    {
        await contexto.Set<IdentidadeDaBanca>().Where(item => item.Id == banca)
            .ExecuteUpdateAsync(alteracao => alteracao.SetProperty(item => item.RetiradaNaVersao, 1));
        await contexto.Set<BancaRequerida>().Where(item => item.Id == banca).ExecuteDeleteAsync();
    }

    internal static async Task<ProcessoSeletivo> SemearAsync(ProcessoSeletivoDbFixture fixture)
    {
        Guid identificador = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await CenarioIdentidadeDasBancas.CarregarAsync(contexto, identificador);
    }
}
