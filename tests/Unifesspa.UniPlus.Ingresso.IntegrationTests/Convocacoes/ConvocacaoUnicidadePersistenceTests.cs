namespace Unifesspa.UniPlus.Ingresso.IntegrationTests.Convocacoes;

using AwesomeAssertions;

using Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;

[Collection(IngressoComPostgres.Name)]
public sealed class ConvocacaoUnicidadePersistenceTests(MonolitoPostgresFixture fixture)
{
    private static readonly TimeProvider Relogio = new RelogioFixo();

    [Fact]
    public async Task Gravar_DuasInscricoesDoMesmoGrupoDeVagas_GravaAsDuasComAMesmaModalidade()
    {
        Chamada chamada = NovaChamada();
        GrupoDeVagasDeOrigem grupo = new GrupoDeVagasDeOrigemDeTeste().Construir();
        Convocacao primeira = NovaConvocacaoComGrupo(chamada, Guid.NewGuid(), grupo);
        Convocacao segunda = NovaConvocacaoComGrupo(chamada, Guid.NewGuid(), grupo);
        await GravarChamadaAsync(chamada);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.ChangeTracker.Clear();
        List<Convocacao> lidas = await contexto.Set<Convocacao>().AsNoTracking().Where(c => c.ChamadaId == chamada.Id).ToListAsync();
        lidas.Select(c => c.Id).Should().BeEquivalentTo(new[] { primeira.Id, segunda.Id });
        lidas.Select(c => c.GrupoDeVagasDeOrigem.Modalidade.Codigo).Should().BeEquivalentTo(new[] { "GERAL", "GERAL" });
    }

    [Fact]
    public async Task Convocar_ChamadaCarregadaComConvocacoesEMesmaInscricao_RecusaRepeticao()
    {
        Chamada chamada = NovaChamada();
        Guid inscricaoId = Guid.NewGuid();
        NovaConvocacao(chamada, inscricaoId, "GERAL");
        await GravarChamadaAsync(chamada);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ChamadaRepository repositorio = new(contexto, Relogio);
        Chamada? carregada = await repositorio.ObterComConvocacoesAsync(chamada.Id);
        carregada.Should().NotBeNull();

        Action repetir = () => carregada!.Convocar(
            inscricaoId, 1, new GrupoDeVagasDeOrigemDeTeste().Construir(), TipoDaConvocacao.Vaga);

        repetir.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task Gravar_MesmaInscricaoNaMesmaChamadaEmContextosIndependentes_BancoRecusaSegunda()
    {
        Chamada chamada = NovaChamada();
        await GravarChamadaAsync(chamada);
        await using AsyncServiceScope primeiroEscopo = fixture.Factory.Services.CreateAsyncScope();
        await using AsyncServiceScope segundoEscopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext primeiro = primeiroEscopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        UniPlusDbContext segundo = segundoEscopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricaoId = Guid.NewGuid();
        await PrepararConvocacaoAsync(primeiro, chamada.Id, inscricaoId);
        // Outra ordem de entrada dá outro protocolo: a recusa tem de vir da inscrição repetida.
        await PrepararConvocacaoAsync(segundo, chamada.Id, inscricaoId, convocadosAntes: 1);
        await primeiro.SaveChangesAsync();
        await ConferirViolacaoDeUnicidadeAsync(segundo);
    }

    [Fact]
    public async Task Gravar_MesmaInscricaoEmOutraChamadaEModalidade_BancoAceita()
    {
        Chamada primeira = NovaChamada();
        Chamada segunda = NovaChamada();
        Guid inscricaoId = Guid.NewGuid();
        Convocacao primeiraConvocacao = NovaConvocacao(primeira, inscricaoId, "GERAL");
        Convocacao segundaConvocacao = NovaConvocacao(segunda, inscricaoId, "OUTRA");
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.AddRange(primeira, segunda);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        List<Convocacao> lidas = await contexto.Set<Convocacao>().AsNoTracking().Where(c => c.InscricaoId == inscricaoId).ToListAsync();
        lidas.Select(c => c.Id).Should().BeEquivalentTo(new[] { primeiraConvocacao.Id, segundaConvocacao.Id });
        lidas.Select(c => c.GrupoDeVagasDeOrigem.Modalidade.Codigo).Should().BeEquivalentTo(new[] { "GERAL", "OUTRA" });
    }

    [Fact]
    public async Task Gravar_AposExclusaoLogicaDaMesmaInscricao_BancoAceitaNovaConvocacao()
    {
        Chamada chamada = NovaChamada();
        Guid inscricaoId = Guid.NewGuid();
        Convocacao anterior = NovaConvocacao(chamada, inscricaoId, "GERAL");
        await GravarChamadaAsync(chamada);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await ExcluirLogicamenteAsync(contexto, anterior);
        Convocacao nova = NovaConvocacao(chamada, inscricaoId, "GERAL");
        contexto.Add(nova);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        List<Convocacao> lidas = await contexto.Set<Convocacao>().IgnoreQueryFilters().AsNoTracking().Where(c => c.InscricaoId == inscricaoId).ToListAsync();
        lidas.Should().ContainSingle(c => c.Id == anterior.Id && c.IsDeleted);
        lidas.Should().ContainSingle(c => c.Id == nova.Id && !c.IsDeleted);
    }

    [Theory]
    [InlineData(true, "modalidade_codigo")]
    [InlineData(false, "modalidade_nome")]
    public async Task Alterar_ModalidadeNulaPorSql_BancoRecusa(bool codigo, string coluna)
    {
        Chamada chamada = NovaChamada();
        Convocacao convocacao = NovaConvocacao(chamada, Guid.NewGuid(), "GERAL");
        await GravarChamadaAsync(chamada);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Func<Task> alterar = () => AnularModalidadeAsync(contexto, convocacao.Id, codigo);
        PostgresException erro = (await alterar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(PostgresErrorCodes.NotNullViolation);
        erro.ColumnName.Should().Be(coluna);
    }

    private static Task<int> AnularModalidadeAsync(UniPlusDbContext contexto, Guid id, bool codigo) => codigo
        ? contexto.Database.ExecuteSqlInterpolatedAsync($"UPDATE ingresso.convocacoes SET modalidade_codigo = NULL WHERE id = {id}")
        : contexto.Database.ExecuteSqlInterpolatedAsync($"UPDATE ingresso.convocacoes SET modalidade_nome = NULL WHERE id = {id}");

    private static async Task PrepararConvocacaoAsync(
        UniPlusDbContext contexto, Guid chamadaId, Guid inscricaoId, int convocadosAntes = 0)
    {
        // Sem rastreamento: os convocados de antes só ocupam a ordem na chamada e não são gravados.
        Chamada chamada = await contexto.Set<Chamada>().AsNoTracking().SingleAsync(c => c.Id == chamadaId);
        for (int ordem = 0; ordem < convocadosAntes; ordem++)
        {
            NovaConvocacao(chamada, Guid.NewGuid(), "GERAL");
        }

        contexto.Add(NovaConvocacao(chamada, inscricaoId, "GERAL"));
    }

    private static async Task ConferirViolacaoDeUnicidadeAsync(UniPlusDbContext contexto)
    {
        Func<Task> gravar = () => contexto.SaveChangesAsync();
        DbUpdateException erro = (await gravar.Should().ThrowAsync<DbUpdateException>()).Which;
        PostgresException postgres = erro.InnerException.Should().BeOfType<PostgresException>().Which;
        postgres.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        postgres.ConstraintName.Should().Be("ux_convocacoes_chamada_inscricao");
    }

    private static async Task ExcluirLogicamenteAsync(UniPlusDbContext contexto, Convocacao convocacao)
    {
        convocacao.MarkAsDeleted("teste", Relogio.GetUtcNow());
        contexto.Update(convocacao);
        await contexto.SaveChangesAsync();
    }

    private async Task GravarChamadaAsync(Chamada chamada)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.Add(chamada);
        await contexto.SaveChangesAsync();
    }

    private static Chamada NovaChamada() => new ChamadaDeTeste().Construir();

    private static Convocacao NovaConvocacao(Chamada chamada, Guid inscricaoId, string codigo) => NovaConvocacaoComGrupo(
        chamada, inscricaoId, new GrupoDeVagasDeOrigemDeTeste { ModalidadeCodigo = codigo }.Construir());

    private static Convocacao NovaConvocacaoComGrupo(Chamada chamada, Guid inscricaoId, GrupoDeVagasDeOrigem grupo) => chamada.Convocar(
        inscricaoId, 1, grupo, TipoDaConvocacao.Vaga);

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 15, 9, 30, 0, TimeSpan.Zero);
    }
}
