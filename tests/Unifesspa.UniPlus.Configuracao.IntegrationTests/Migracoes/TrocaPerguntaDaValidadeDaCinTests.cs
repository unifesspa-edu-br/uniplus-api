namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

public sealed class TrocaPerguntaDaValidadeDaCinTests : IAsyncLifetime, IDisposable
{
    private const string Anterior = "20261201171440_Inicial";
    private const string Atual = "20261203001727_TrocaPerguntaDaValidadeDaCin";
    private const string Codigo = "CIN_TEM_DATA_DE_VALIDADE";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private MonolitoDbContext _contexto = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>().UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options;
        _contexto = new MonolitoDbContext(options);
        await PreRequisitosDoBanco.AplicarAsync(_contexto);
        await Migrador.MigrateAsync(Anterior);
    }

    public async Task DisposeAsync()
    {
        await _contexto.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public void Dispose() => _contexto?.Dispose();

    private IMigrator Migrador => _contexto.GetService<IMigrator>();

    [Fact]
    public async Task Migrar_SemLinha_InsereDadoSemeado()
    {
        await Migrador.MigrateAsync(Atual);
        (await LerAsync()).Should().Be((Guid.Parse("fa700000-0000-7000-8000-000000000084"), "A CIN tem data de validade", "Se a CIN do candidato tem data de validade impressa.", true, "PENDENTE"));
        (await AntigoAtivoAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Migrar_ComMesmosEixos_AdotaEPreservaEdicaoEAprovacao()
    {
        await CriarLinhaAsync("PESSOAL");
        await Migrador.MigrateAsync(Atual);
        (await LerAsync()).Should().Be((Guid.Parse("fa700000-0000-7000-8000-000000000099"), "Nome editado", "Descrição editada", true, "APROVADA"));
        (await AntigoAtivoAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Migrar_ComEixoDiferente_FalhaSemGravar()
    {
        await CriarLinhaAsync("SENSIVEL");
        Func<Task> migrar = () => Migrador.MigrateAsync(Atual);
        (await migrar.Should().ThrowAsync<PostgresException>()).Which.MessageText.Should().Contain(Codigo);
        (await LerAsync()).Should().Be((Guid.Parse("fa700000-0000-7000-8000-000000000099"), "Nome editado", "Descrição editada", false, "APROVADA"));
        (await AntigoAtivoAsync()).Should().BeTrue();
        (await _contexto.Database.GetAppliedMigrationsAsync()).Should().Equal(Anterior);
    }

    [Fact]
    public async Task Migrar_NovamenteAposDown_PreservaDadoInserido()
    {
        await Migrador.MigrateAsync(Atual);
        (Guid Id, string Nome, string Descricao, bool Semeado, string Aprovacao) antes = await LerAsync();
        await Migrador.MigrateAsync(Anterior);
        await Migrador.MigrateAsync(Atual);
        (await LerAsync()).Should().Be(antes);
        (await AntigoAtivoAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Reverter_Migracao_ReativaAntigoEMantemNovo()
    {
        await Migrador.MigrateAsync(Atual);
        (Guid Id, string Nome, string Descricao, bool Semeado, string Aprovacao) antes = await LerAsync();
        await Migrador.MigrateAsync(Anterior);
        (await AntigoAtivoAsync()).Should().BeTrue();
        (await LerAsync()).Should().Be(antes);
    }

    [Fact]
    public async Task Migrar_SemIdade_InsereComDependenciaEProtecaoPendente()
    {
        await Migrador.MigrateAsync(Atual);
        (await LerIdadeAsync()).Should().Be((Guid.Parse("fa700000-0000-7000-8000-000000000085"), "Idade na data do envio", true, "PENDENTE", "DATA_NASCIMENTO"));
    }

    [Fact]
    public async Task Migrar_ComIdadeDeMesmosEixos_AdotaPreservandoDependenciasEAprovacao()
    {
        await CriarIdadeAsync("DATA_NASCIMENTO");
        await Migrador.MigrateAsync(Atual);
        (await LerIdadeAsync()).Should().Be((Guid.Parse("fa700000-0000-7000-8000-000000000098"), "Nome editado", true, "APROVADA", "DATA_NASCIMENTO"));
    }

    [Fact]
    public async Task Migrar_ComDependenciaDaIdadeDiferente_FalhaSemGravar()
    {
        await CriarIdadeAsync("OUTRA_DEPENDENCIA");
        Func<Task> migrar = () => Migrador.MigrateAsync(Atual);
        (await migrar.Should().ThrowAsync<PostgresException>()).Which.MessageText.Should().Contain("IDADE_NA_DATA_DO_ENVIO");
        (await LerIdadeAsync()).Should().Be((Guid.Parse("fa700000-0000-7000-8000-000000000098"), "Nome editado", false, "APROVADA", "OUTRA_DEPENDENCIA"));
        (await AntigoAtivoAsync()).Should().BeTrue();
        (await _contexto.Database.GetAppliedMigrationsAsync()).Should().Equal(Anterior);
        (await _contexto.DadosCandidato.AnyAsync(static d => d.Codigo == Codigo)).Should().BeFalse();
    }

    private Task<int> CriarIdadeAsync(string dependencia) => _contexto.Database.ExecuteSqlInterpolatedAsync($"""
        INSERT INTO configuracao.dados_do_candidato
            (id, codigo, nome, descricao, tipo, origem, quantidade_de_valores, fonte_do_valor, escopo,
             fase_de_disponibilidade, classificacao_protecao, finalidade_tratamento, hipotese_legal,
             semeado_pelo_sistema, ativo, created_at, dependencias, regras_padrao,
             protecao_situacao, protecao_ciclo, protecao_manifestacao_desfavoravel, protecao_manifestacoes_no_ciclo)
        VALUES ('fa700000-0000-7000-8000-000000000098', 'IDADE_NA_DATA_DO_ENVIO', 'Nome editado', 'Descrição editada',
            'NUMERICO', 'CALCULADO', 'VALOR_UNICO', 'ATRIBUTO_CANDIDATO:IDADE_NA_DATA_DO_ENVIO', 'CANDIDATO',
            'INSCRICAO', 'PESSOAL', 'Conferir a validade da CIN do candidato, que depende da idade dele na data do envio.', 'CUMPRIMENTO_OBRIGACAO_LEGAL',
            false, true, '2026-01-01 00:00:00+00', ARRAY[{dependencia}]::text[], '[]'::jsonb, 'APROVADA', 1, false, 0)
        """);

    private async Task<(Guid Id, string Nome, bool Semeado, string Aprovacao, string Dependencia)> LerIdadeAsync()
    {
        await using NpgsqlConnection conexao = new NpgsqlConnection(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new NpgsqlCommand("SELECT id, nome, semeado_pelo_sistema, protecao_situacao, dependencias FROM configuracao.dados_do_candidato WHERE codigo = 'IDADE_NA_DATA_DO_ENVIO'", conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().BeTrue();
        return (leitor.GetGuid(0), leitor.GetString(1), leitor.GetBoolean(2), leitor.GetString(3), leitor.GetFieldValue<string[]>(4).Single());
    }

    private Task<int> CriarLinhaAsync(string classificacao) => _contexto.Database.ExecuteSqlInterpolatedAsync($"""
        INSERT INTO configuracao.dados_do_candidato
            (id, codigo, nome, descricao, tipo, origem, quantidade_de_valores, fonte_do_valor, escopo,
             fase_de_disponibilidade, classificacao_protecao, finalidade_tratamento, hipotese_legal,
             semeado_pelo_sistema, ativo, created_at, dependencias, regras_padrao,
             protecao_situacao, protecao_ciclo, protecao_manifestacao_desfavoravel, protecao_manifestacoes_no_ciclo)
        VALUES ('fa700000-0000-7000-8000-000000000099', {Codigo}, 'Nome editado', 'Descrição editada',
            'SIM_OU_NAO', 'DECLARADO', 'VALOR_UNICO', 'CAMPO_FORMULARIO:CIN_TEM_DATA_DE_VALIDADE', 'CANDIDATO',
            'INSCRICAO', {classificacao}, 'Identificação do candidato no processo seletivo.', 'CUMPRIMENTO_OBRIGACAO_LEGAL',
            false, true, '2026-01-01 00:00:00+00', ARRAY[]::text[], '[]'::jsonb, 'APROVADA', 1, false, 0)
        """);

    private async Task<(Guid Id, string Nome, string Descricao, bool Semeado, string Aprovacao)> LerAsync()
    {
        await using NpgsqlConnection conexao = new NpgsqlConnection(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new NpgsqlCommand("SELECT id, nome, descricao, semeado_pelo_sistema, protecao_situacao FROM configuracao.dados_do_candidato WHERE codigo = 'CIN_TEM_DATA_DE_VALIDADE'", conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().BeTrue();
        return (leitor.GetGuid(0), leitor.GetString(1), leitor.GetString(2), leitor.GetBoolean(3), leitor.GetString(4));
    }

    private async Task<bool> AntigoAtivoAsync() => await _contexto.DadosCandidato
        .Where(static d => d.Codigo == "CIN_VALIDADE_INDETERMINADA").Select(static d => d.Ativo).SingleAsync();
}
