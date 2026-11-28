namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>
/// O banco é a última proteção do ciclo do item no registro dos atos: a unicidade por processo, item e ciclo e as três
/// restrições (ciclo só na publicação original, ciclo mínimo 1, publicação substituída só do ciclo 2 em diante) recusam o que a
/// entidade, sozinha, já não deixaria gravar.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class CicloDoItemNoRegistroDoAtoTests
{
    private const string UnicidadePorCiclo = "ux_atos_do_processo_item_original";
    private const string CicloSoNaOriginal = "ck_atos_do_processo_ciclo_so_na_original";
    private const string CicloMinimo = "ck_atos_do_processo_ciclo_minimo";
    private const string SubstituidaSoDoCicloDoisEmDiante = "ck_atos_do_processo_substituida";

    private readonly CascadingFixture _fixture;

    public CicloDoItemNoRegistroDoAtoTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "O mesmo item publicado em ciclos seguidos, com a correção do ciclo 1, é gravado")]
    public async Task CiclosSeguidosECorrecao_SaoGravados()
    {
        Cenario cenario = await SemearAsync();
        Guid cicloUm = await cenario.GravarOriginalAsync(1, null);

        Guid cicloDois = await cenario.GravarOriginalAsync(2, cicloUm);
        Guid correcao = await cenario.GravarCorrecaoAsync(cicloUm);

        (await cenario.CiclosGravadosAsync()).Should().BeEquivalentTo(new Dictionary<Guid, int?> { [cicloUm] = 1, [cicloDois] = 2, [correcao] = null });
    }

    [Fact(DisplayName = "Duas publicações originais do mesmo item no mesmo ciclo são recusadas pelo índice único por processo, item e ciclo")]
    public async Task DuasOriginaisDoMesmoCiclo_SaoRecusadasPeloIndiceUnico()
    {
        Cenario cenario = await SemearAsync();
        await cenario.GravarOriginalAsync(1, null);

        string? restricao = await RestricaoViolada(() => cenario.GravarOriginalAsync(1, null));

        restricao.Should().Be(UnicidadePorCiclo);
    }

    [Fact(DisplayName = "O ciclo 0 é recusado pela restrição do ciclo mínimo")]
    public async Task CicloZero_ERecusadoPeloMinimo()
    {
        Cenario cenario = await SemearAsync();
        Guid original = await cenario.GravarOriginalAsync(1, null);

        string? restricao = await RestricaoViolada(() => cenario.MudarOCicloAsync(original, 0));

        restricao.Should().Be(CicloMinimo);
    }

    [Fact(DisplayName = "O ciclo 2 sem a publicação substituída é recusado pela restrição da publicação substituída")]
    public async Task CicloDoisSemSubstituida_ERecusado()
    {
        Cenario cenario = await SemearAsync();
        Guid original = await cenario.GravarOriginalAsync(1, null);

        string? restricao = await RestricaoViolada(() => cenario.MudarOCicloAsync(original, 2));

        restricao.Should().Be(SubstituidaSoDoCicloDoisEmDiante);
    }

    [Fact(DisplayName = "O ciclo no ato que corrige outro é recusado pela restrição do ciclo só na publicação original")]
    public async Task CicloNaCorrecao_ERecusado()
    {
        Cenario cenario = await SemearAsync();
        Guid original = await cenario.GravarOriginalAsync(1, null);
        Guid correcao = await cenario.GravarCorrecaoAsync(original);

        string? restricao = await RestricaoViolada(() => cenario.MudarOCicloAsync(correcao, 1));

        restricao.Should().Be(CicloSoNaOriginal);
    }

    [Fact(DisplayName = "A publicação original sem ciclo é recusada pela restrição do ciclo só na publicação original")]
    public async Task OriginalSemCiclo_ERecusada()
    {
        Cenario cenario = await SemearAsync();
        Guid original = await cenario.GravarOriginalAsync(1, null);

        string? restricao = await RestricaoViolada(() => cenario.RemoverOCicloAsync(original));

        restricao.Should().Be(CicloSoNaOriginal);
    }

    /// <summary>O nome da restrição que o banco violou; nulo quando a operação foi aceita.</summary>
    private static async Task<string?> RestricaoViolada(Func<Task> operacao)
    {
        try
        {
            await operacao();

            return null;
        }
        catch (Exception erro) when (PostgresDe(erro) is not null)
        {
            return PostgresDe(erro)!.ConstraintName;
        }
    }

    private static PostgresException? PostgresDe(Exception erro)
    {
        for (Exception? atual = erro; atual is not null; atual = atual.InnerException)
        {
            if (atual is PostgresException postgres)
            {
                return postgres;
            }
        }

        return null;
    }

    private async Task<Cenario> SemearAsync()
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            db, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Ciclo do item no registro {Guid.CreateVersion7()}" });
        List<FaseCronograma> fases = await db.FasesCronograma.AsNoTracking().Include(fase => fase.Produtos)
            .Where(fase => fase.ProcessoSeletivoId == processo.Id).ToListAsync();
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.Dos(fases, []).Values.First();

        return new(_fixture.Factory.Services, processo.Id, documento.Id, item);
    }

    /// <summary>O processo semeado, o documento que os atos citam e o item do edital que eles cumprem.</summary>
    private sealed record Cenario(IServiceProvider Servicos, Guid ProcessoId, Guid DocumentoId, IdentidadeDoItemDoEdital Item)
    {
        internal Task<Guid> GravarOriginalAsync(int ciclo, Guid? substituida) =>
            GravarAsync(PublicacaoDoItemDoEdital.Original(Item, ciclo, substituida), atoCorrigidoId: null);

        internal Task<Guid> GravarCorrecaoAsync(Guid atoCorrigidoId) =>
            GravarAsync(PublicacaoDoItemDoEdital.Correcao(Item), atoCorrigidoId);

        internal async Task MudarOCicloAsync(Guid atoId, int ciclo)
        {
            await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
            await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database
                .ExecuteSqlInterpolatedAsync($"UPDATE selecao.atos_do_processo SET ciclo_do_item = {ciclo} WHERE id = {atoId}");
        }

        internal async Task RemoverOCicloAsync(Guid atoId)
        {
            await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
            await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database
                .ExecuteSqlInterpolatedAsync($"UPDATE selecao.atos_do_processo SET ciclo_do_item = NULL WHERE id = {atoId}");
        }

        internal async Task<Dictionary<Guid, int?>> CiclosGravadosAsync()
        {
            await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();

            return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AtosDoProcesso.AsNoTracking()
                .Where(ato => ato.ProcessoSeletivoId == ProcessoId).ToDictionaryAsync(ato => ato.Id, ato => ato.CicloDoItem);
        }

        private async Task<Guid> GravarAsync(PublicacaoDoItemDoEdital publicacao, Guid? atoCorrigidoId)
        {
            Guid atoId = Guid.CreateVersion7();
            await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
            UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
            db.AtosDoProcesso.Add(AtoDoProcesso.Registrar(
                new NovoAtoDoProcesso(
                    atoId, ProcessoId, Item.AtoCodigo, "Resultado", "7/2027", new DateOnly(2027, 1, 20), "Diretor do CEPS", "ceps", "psm-medicina-2027", DocumentoId, [],
                    publicacao, atoCorrigidoId, atoCorrigidoId is null ? null : "Nome trocado"),
                TimeProvider.System.GetUtcNow()).Value!);
            await db.SaveChangesAsync();

            return atoId;
        }
    }
}
