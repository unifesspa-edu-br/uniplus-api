namespace Unifesspa.UniPlus.Ingresso.IntegrationTests.Convocacoes;

using AwesomeAssertions;

using Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

[Collection(IngressoComPostgres.Name)]
public sealed class ChamadaPersistenceTests(MonolitoPostgresFixture fixture)
{
    [Fact]
    public async Task Gravar_Chamada_LeProcessoFaseVersaoEPeriodo()
    {
        Chamada gravada = new ChamadaDeTeste().Construir();
        await GravarAsync(gravada);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        Chamada lida = await contexto.Set<Chamada>().AsNoTracking().SingleAsync(c => c.Id == gravada.Id);

        lida.ProcessoSeletivoId.Should().Be(gravada.ProcessoSeletivoId);
        lida.FaseChave.Should().Be(gravada.FaseChave);
        lida.VersaoConfiguracaoId.Should().Be(gravada.VersaoConfiguracaoId);
        lida.PeriodoDeEnvio.Should().Be(gravada.PeriodoDeEnvio);
        lida.CreatedBy.Should().NotBeNullOrWhiteSpace();
    }

    [Fact(DisplayName = "Duas chamadas criadas com o mesmo período são gravadas, cada uma com o seu")]
    public async Task Gravar_DuasChamadasComOMesmoPeriodo_CadaUmaLeOSeu()
    {
        PeriodoDeEnvio periodo = PeriodoDeEnvio.Criar(ChamadaDeTeste.Publicacao.AddDays(1), ChamadaDeTeste.Publicacao.AddDays(5)).Value!;
        Chamada primeira = ChamadaCom(periodo);
        Chamada segunda = ChamadaCom(periodo);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.AddRange(primeira, segunda);
        await contexto.SaveChangesAsync();

        List<Chamada> lidas = await contexto.Set<Chamada>().AsNoTracking()
            .Where(c => c.Id == primeira.Id || c.Id == segunda.Id)
            .ToListAsync();

        lidas.Should().HaveCount(2).And.OnlyContain(c => c.PeriodoDeEnvio == periodo);
    }

    [Fact]
    public async Task Gravar_MesmoNumeroNoProcessoEFaseDeChamadaExcluida_BancoRecusa()
    {
        Chamada anterior = new ChamadaDeTeste().Construir();
        anterior.MarkAsDeleted("teste", ChamadaDeTeste.Publicacao);
        await GravarAsync(anterior);

        Func<Task> gravar = () => GravarAsync(new ChamadaDeTeste { ProcessoSeletivoId = anterior.ProcessoSeletivoId }.Construir());

        DbUpdateException erro = (await gravar.Should().ThrowAsync<DbUpdateException>()).Which;
        erro.InnerException.Should().BeOfType<PostgresException>().Which.ConstraintName.Should().Be("ux_chamadas_processo_fase_numero");
    }

    [Theory]
    [InlineData("habilitacao", 2)]
    [InlineData("outra_fase", 1)]
    public async Task Gravar_OutroNumeroOuOutraFaseDoMesmoProcesso_BancoAceita(string faseChave, int numero)
    {
        Chamada primeira = new ChamadaDeTeste().Construir();
        Chamada segunda = new ChamadaDeTeste { ProcessoSeletivoId = primeira.ProcessoSeletivoId, FaseChave = faseChave, Numero = numero }.Construir();
        await GravarAsync(primeira);

        Func<Task> gravar = () => GravarAsync(segunda);

        await gravar.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Alterar_FimDoEnvioIgualAoInicioPorSql_BancoRecusa()
    {
        Chamada chamada = new ChamadaDeTeste().Construir();
        await GravarAsync(chamada);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        Func<Task> alterar = () => contexto.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ingresso.chamadas SET fim_do_envio = inicio_do_envio WHERE id = {chamada.Id}");

        (await alterar.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be("ck_chamadas_periodo_de_envio");
    }

    private static Chamada ChamadaCom(PeriodoDeEnvio periodo) => Chamada.Criar(
        Guid.NewGuid(), ChaveLocal.Criar("habilitacao").Value, Guid.NewGuid(), 1, periodo, ChamadaDeTeste.Publicacao).Value!;

    private async Task GravarAsync(Chamada chamada)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.Add(chamada);
        await contexto.SaveChangesAsync();
    }
}
