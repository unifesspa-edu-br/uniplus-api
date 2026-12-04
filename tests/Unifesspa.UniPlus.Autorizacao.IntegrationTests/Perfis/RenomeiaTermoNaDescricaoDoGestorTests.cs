namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Perfis;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

public sealed class RenomeiaTermoNaDescricaoDoGestorTests : IAsyncLifetime, IDisposable
{
    private const string Inicial = "20261201171440_Inicial";
    private const string Anterior = "20261204105304_DeclaraNovoAceiteNaVersaoDoTermo";
    private const string Atual = "20261204110000_RenomeiaTermoNaDescricaoDoGestor";
    private const string DescricaoNova = "Opera as concessões de acesso, mantém os perfis de acesso e publica o Termo de Confidencialidade e Responsabilidade.";
    private const string DescricaoAntiga = "Opera as concessões de acesso, mantém os perfis de acesso e publica o termo de responsabilidade.";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private MonolitoDbContext _contexto = null!;

    private IMigrator Migrador => _contexto.GetService<IMigrator>();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options;
        _contexto = new MonolitoDbContext(opcoes);
        await PreRequisitosDoBanco.AplicarAsync(_contexto);
        await Migrador.MigrateAsync(Inicial);
        await Migrador.MigrateAsync(Anterior);
    }

    public async Task DisposeAsync()
    {
        await _contexto.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public void Dispose() => _contexto?.Dispose();

    [Fact]
    public async Task Migrar_ComIdentificadorDiferente_AtualizaPerfilPelaGovernanca()
    {
        await TrocarPerfilDeGovernancaAsync();
        await Migrador.MigrateAsync(Atual);
        (await LerDescricaoAsync("019a0000-0000-7000-8000-000000000099")).Should().Be(DescricaoNova);
        (await LerDescricaoAsync("019a0000-0000-7000-8000-000000000001")).Should().Be(DescricaoAntiga);
    }

    [Fact]
    public async Task Migrar_ComIdentificadorSemeado_AtualizaDescricao()
    {
        await Migrador.MigrateAsync(Atual);
        (await LerDescricaoAsync("019a0000-0000-7000-8000-000000000001")).Should().Be(DescricaoNova);
    }

    [Fact]
    public async Task Migrar_Novamente_MantemDescricao()
    {
        await Migrador.MigrateAsync(Atual);
        await Migrador.MigrateAsync(Anterior);
        (await LerDescricaoAsync("019a0000-0000-7000-8000-000000000001")).Should().Be(DescricaoNova);
        await Migrador.MigrateAsync(Atual);
        (await LerDescricaoAsync("019a0000-0000-7000-8000-000000000001")).Should().Be(DescricaoNova);
    }

    private Task<int> TrocarPerfilDeGovernancaAsync() => _contexto.Database.ExecuteSqlRawAsync("""
        UPDATE autorizacao.perfis SET governanca = NULL WHERE governanca = 'GESTOR_DE_ACESSOS';
        INSERT INTO autorizacao.perfis (id, nome, descricao, ativo, governanca, created_at)
        VALUES ('019a0000-0000-7000-8000-000000000099', 'Outro gestor',
            'Descrição anterior', true, 'GESTOR_DE_ACESSOS', now());
        """);

    private async Task<string> LerDescricaoAsync(string id) => await _contexto.Database
        .SqlQuery<string>($"SELECT descricao AS \"Value\" FROM autorizacao.perfis WHERE id = {Guid.Parse(id)}")
        .SingleAsync();
}
