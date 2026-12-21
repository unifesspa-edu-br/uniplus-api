namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;

internal sealed class CenarioDeNomesIdentificadores(CascadingFixture fixture)
{
    public async Task<CenarioDeAcessoAosDados> SemearAsync(string nome)
        => await ComClassificacaoAsync(async () =>
        {
            ProcessoPublicado processo = await new MontagemDoProcesso(fixture, new RequisicoesAutenticadas(fixture)).PublicarAsync(nome);
            return await new MontagemDasInscricoes(fixture).SemearAsync(processo, nomesIdentificadores: true);
        });

    public async Task<T> ComClassificacaoAsync<T>(Func<Task<T>> preparar)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IQueryable<DadoCandidato> nomes = db.Set<DadoCandidato>().Where(d => PreferenciaDoNome.CodigosDosNomes.Contains(d.Codigo));
        List<DadoCandidato> originais = await nomes.AsNoTracking().ToListAsync();
        try
        {
            await nomes.ExecuteUpdateAsync(s => s.SetProperty(d => d.ClassificacaoProtecao, ClassificacaoDeProtecao.Identificador));
            return await preparar();
        }
        finally
        {
            await RestaurarAsync(db, originais);
        }
    }

    public Task ConcederAsync(CenarioDeAcessoAosDados cenario, PermissaoSelecao permissao) =>
        new ConcessoesDasPersonas(fixture).ConcederAsync(PersonasDoAcesso.Leandro, cenario.Processo.UnidadeId, PermissaoSelecao.InscricoesConsultar, permissao);

    private static async Task RestaurarAsync(UniPlusDbContext db, List<DadoCandidato> originais)
    {
        List<Exception> falhas = [];
        foreach (DadoCandidato original in originais)
        {
            Exception? falha = await TentarRestaurarAsync(db, original);
            if (falha is not null)
            {
                falhas.Add(falha);
            }
        }

        if (falhas.Count > 0)
        {
            throw new AggregateException("Não foi possível restaurar a classificação original dos nomes no cadastro.", falhas);
        }
    }

    private static async Task<Exception?> TentarRestaurarAsync(UniPlusDbContext db, DadoCandidato original)
    {
        try
        {
            await db.Set<DadoCandidato>().Where(d => d.Id == original.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.ClassificacaoProtecao, original.ClassificacaoProtecao));
            return null;
        }
        catch (DbException excecao)
        {
            return excecao;
        }
        catch (InvalidOperationException excecao)
        {
            return excecao;
        }
    }
}
