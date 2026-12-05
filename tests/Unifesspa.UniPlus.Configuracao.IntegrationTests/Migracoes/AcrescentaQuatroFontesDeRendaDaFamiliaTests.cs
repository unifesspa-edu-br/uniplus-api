namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Monolito.Persistencia;

public sealed class AcrescentaQuatroFontesDeRendaDaFamiliaTests : IAsyncLifetime, IDisposable
{
    private const string Anterior = "20261204110000_RenomeiaTermoNaDescricaoDoGestor";
    private const string Atual = "20261205020447_AcrescentaQuatroFontesDeRendaDaFamilia";
    private static readonly Guid DadoId = Guid.Parse("fa700000-0000-7000-8000-000000000069");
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
        await Migrador.MigrateAsync(Anterior);
    }

    public async Task DisposeAsync()
    {
        await _contexto.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public void Dispose() => _contexto?.Dispose();

    [Fact]
    public async Task Migrar_ComSeteValores_AcrescentaQuatroEPreservaOsAnteriores()
    {
        List<Opcao> anteriores = await LerAsync();
        anteriores.Should().HaveCount(7);
        await Migrador.MigrateAsync(Atual);
        List<Opcao> valores = await LerAsync();
        valores.Take(7).Should().Equal(anteriores);
        valores.Skip(7).Should().Equal(Novas());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task Migrar_ComCodigosExistentes_PreservaValoresSemDuplicar(int quantidade)
    {
        foreach (Opcao opcao in Novas().Take(quantidade))
        {
            await InserirExistenteAsync(opcao);
        }
        List<Opcao> existentes = (await LerAsync()).Skip(7).ToList();
        await Migrador.MigrateAsync(Atual);
        List<Opcao> valores = await LerAsync();
        valores.Should().HaveCount(11);
        valores.Where(v => existentes.Any(e => e.Codigo == v.Codigo)).Should().Equal(existentes);
    }

    [Fact]
    public async Task Migrar_NovamenteAposReversao_MantemTodosOsValores()
    {
        await Migrador.MigrateAsync(Atual);
        List<Opcao> anteriores = await LerAsync();
        await Migrador.MigrateAsync(Anterior);
        await Migrador.MigrateAsync(Atual);
        (await LerAsync()).Should().Equal(anteriores);
    }

    [Fact]
    public async Task Catalogo_AgregadoDaFamilia_HerdaAsQuatroNovasOpcoesDoMembro()
    {
        await Migrador.MigrateAsync(Atual);
        DadoCandidato membro = await _contexto.Set<DadoCandidato>().AsNoTracking()
            .Include(d => d.ValoresDominioDeclarados).SingleAsync(d => d.Id == DadoId);
        DadoCandidato agregado = CriarAgregado(membro);
        VocabularioDoCatalogo.ParaRegras([membro, agregado])["CATEGORIAS_RENDA_FAMILIA"].Valores
            .Select(v => v.Codigo).Should().Contain(Novas().Select(v => v.Codigo));
        agregado.ValoresDominioDeclarados.Should().BeEmpty();
    }

    private static DadoCandidato CriarAgregado(DadoCandidato membro) => CriacaoDoDado.CriarAgregadoDoAdministrador(
        new DescritivoDoDado("CATEGORIAS_RENDA_FAMILIA", "Categorias de renda", "Categorias de renda da família."),
        membro.Codigo, new CatalogoDeDados([membro], []),
        new DefinicaoDoDado(null, null, null, null, "HABILITACAO", null, ClassificacaoDeProtecao.Pessoal,
            "Comprovação da renda familiar.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    private Task<int> InserirExistenteAsync(Opcao opcao) => _contexto.Database.ExecuteSqlInterpolatedAsync($"""
        INSERT INTO configuracao.opcoes_dos_dados (id, dado_do_candidato_id, codigo, descricao, ordem, ativo, created_at)
        VALUES ({Guid.NewGuid()}, {DadoId}, {opcao.Codigo}, 'Descrição existente', {opcao.Ordem}, false, '2026-01-01 00:00:00+00')
        """);

    private async Task<List<Opcao>> LerAsync() => await _contexto.Set<DadoValorDominio>().AsNoTracking()
        .Where(v => v.DadoCandidatoId == DadoId).OrderBy(v => v.Ordem)
        .Select(v => new Opcao(v.Id, v.Codigo, v.Descricao, v.Ordem, v.Ativo)).ToListAsync();

    private static Opcao[] Novas() =>
    [
        new(Guid.Parse("fa70d000-0000-7000-8000-000000000143"), "TRABALHO_INFORMAL_OU_ESPORADICO", "Trabalho informal ou esporádico", 7, true),
        new(Guid.Parse("fa70d000-0000-7000-8000-000000000144"), "COMERCIANTE_OU_EMPRESARIO", "Comerciante ou empresário", 8, true),
        new(Guid.Parse("fa70d000-0000-7000-8000-000000000145"), "MEI", "Microempreendedor individual (MEI)", 9, true),
        new(Guid.Parse("fa70d000-0000-7000-8000-000000000146"), "PENSAO_ALIMENTICIA_OU_AUXILIO_TERCEIROS", "Pensão alimentícia ou auxílio financeiro de terceiros", 10, true),
    ];

    private sealed record Opcao(Guid Id, string Codigo, string? Descricao, int Ordem, bool Ativo);
}
