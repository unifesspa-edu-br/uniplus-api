namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public sealed class TornaTipoDeDeficienciaDeVariosValoresTests : IAsyncLifetime, IDisposable
{
    private const string Anterior = "20261205164515_AtualizaBaseLegalDasModalidadesDeAcaoAfirmativa";
    private const string Atual = "20261205233640_TornaTipoDeDeficienciaDeVariosValores";
    private const string NomeAntigo = "Tipo de deficiência";
    private const string NomeNovo = "Tipos de deficiência";
    private const string DescricaoAntiga = "Tipo de deficiência do candidato com deficiência, entre os do cadastro de tipos de deficiência.";
    private const string DescricaoNova = "Tipos de deficiência do candidato com deficiência, entre os do cadastro de tipos de deficiência.";
    private const string RotuloNovo = "Quais são os seus tipos de deficiência?";
    private const string AjudaNova = "Marque todos os que se aplicam a você. Quem tem deficiência múltipla marca cada uma delas.";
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
    public async Task Migrar_ComItensESubitens_AlteraEscolhasEPreservaTextoPersonalizado()
    {
        await InserirModelosAsync();
        await Migrador.MigrateAsync(Atual);
        (await LerCamposAsync()).Should().Equal(
            ("A", "ESCOLHA_MULTIPLA", RotuloNovo, AjudaNova),
            ("B", "ESCOLHA_MULTIPLA", "Rótulo ajustado", "Ajuda ajustada"),
            ("C", "ESCOLHA_MULTIPLA", RotuloNovo, AjudaNova),
            ("D", "ESCOLHA_MULTIPLA", RotuloNovo, AjudaNova),
            ("D", "ESCOLHA_MULTIPLA", "Rótulo ajustado", "Ajuda ajustada"));
    }

    [Fact]
    public async Task Migrar_Novamente_NaoRegravaModelosNemCatalogo()
    {
        await InserirModelosAsync();
        await Migrador.MigrateAsync(Atual);
        string[] antes = await LerEstadoAsync();
        await AplicarNovamenteAsync();
        (await LerEstadoAsync()).Should().Equal(antes);
    }

    [Fact]
    public async Task Reverter_AposMigracao_DevolveConteudoECatalogoOriginais()
    {
        await InserirModelosAsync();
        string[] antes = await LerConteudosAsync();
        (string Quantidade, string Nome, string Descricao) catalogo = await LerCatalogoAsync();
        await Migrador.MigrateAsync(Atual);
        await Migrador.MigrateAsync(Anterior);
        (await LerConteudosAsync()).Should().Equal(antes);
        (await LerCatalogoAsync()).Should().Be(catalogo);
    }

    [Theory]
    [InlineData("VALOR_UNICO")]
    [InlineData("VARIOS_VALORES")]
    public async Task Migrar_ComQuantidadeAnteriorOuJaAlterada_AtualizaTextosDaSemente(string quantidade)
    {
        await DefinirCatalogoAsync(quantidade, NomeAntigo, DescricaoAntiga);
        await Migrador.MigrateAsync(Atual);
        (await LerCatalogoAsync()).Should().Be(("VARIOS_VALORES", NomeNovo, DescricaoNova));
    }

    [Theory]
    [InlineData("VALOR_UNICO")]
    [InlineData("VARIOS_VALORES")]
    public async Task Reverter_ComQuantidadeAnteriorOuJaAlterada_RestauraTextosDaSemente(string quantidade)
    {
        await Migrador.MigrateAsync(Atual);
        await DefinirCatalogoAsync(quantidade, NomeNovo, DescricaoNova);
        await Migrador.MigrateAsync(Anterior);
        (await LerCatalogoAsync()).Should().Be(("VALOR_UNICO", NomeAntigo, DescricaoAntiga));
    }

    [Fact]
    public async Task MigrarEReverter_ComTextosPersonalizados_PreservaCadaTexto()
    {
        await DefinirCatalogoAsync("VALOR_UNICO", "Nome ajustado", "Descrição ajustada");
        await Migrador.MigrateAsync(Atual);
        (await LerCatalogoAsync()).Should().Be(("VARIOS_VALORES", "Nome ajustado", "Descrição ajustada"));
        await Migrador.MigrateAsync(Anterior);
        (await LerCatalogoAsync()).Should().Be(("VALOR_UNICO", "Nome ajustado", "Descrição ajustada"));
    }

    [Theory]
    [InlineData(NomeAntigo, "Descrição ajustada", NomeNovo, "Descrição ajustada")]
    [InlineData("Nome ajustado", DescricaoAntiga, "Nome ajustado", DescricaoNova)]
    public async Task Migrar_ComUmTextoPersonalizado_AtualizaApenasOTextoDaSemente(
        string nome, string descricao, string nomeEsperado, string descricaoEsperada)
    {
        await DefinirCatalogoAsync("VARIOS_VALORES", nome, descricao);
        await Migrador.MigrateAsync(Atual);
        (await LerCatalogoAsync()).Should().Be(("VARIOS_VALORES", nomeEsperado, descricaoEsperada));
        await Migrador.MigrateAsync(Anterior);
        (await LerCatalogoAsync()).Should().Be(("VALOR_UNICO", nome, descricao));
    }

    private Task<int> InserirModelosAsync() => ExecutarSqlAsync("""
        INSERT INTO configuracao.modelos_formulario (id, codigo, nome, serve_a_fase_de_inscricao, obrigatorio, conteudo, ativo, created_at)
        SELECT gen_random_uuid(), codigo, codigo, false, false, conteudo::jsonb, true, '2026-01-01 00:00:00+00'
        FROM (VALUES
            ('A', '{"itens":[{"codigoDoDado":"TIPO_DEFICIENCIA","tipoDeCampo":"ESCOLHA_UNICA","rotulo":"Tipo de deficiência","ajuda":null}],"grupos":[]}'),
            ('B', '{"itens":[{"codigoDoDado":"TIPO_DEFICIENCIA","tipoDeCampo":"ESCOLHA_UNICA","rotulo":"Rótulo ajustado","ajuda":"Ajuda ajustada"}],"grupos":[]}'),
            ('C', '{"itens":[],"grupos":[{"subitens":[{"codigoDoDado":"TIPO_DEFICIENCIA","tipoDeCampo":"ESCOLHA_UNICA","rotulo":"Tipo de deficiência","ajuda":null}]}]}'),
            ('D', '{"itens":[{"codigoDoDado":"TIPO_DEFICIENCIA","tipoDeCampo":"ESCOLHA_UNICA","rotulo":"Tipo de deficiência","ajuda":null},{"codigoDoDado":"TIPO_DEFICIENCIA","tipoDeCampo":"ESCOLHA_UNICA","rotulo":"Rótulo ajustado","ajuda":"Ajuda ajustada"}],"grupos":[]}')
        ) AS modelos(codigo, conteudo)
        """);

    private Task<int> DefinirCatalogoAsync(string quantidade, string nome, string descricao) =>
        _contexto.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE configuracao.dados_do_candidato SET quantidade_de_valores = {quantidade}, nome = {nome}, descricao = {descricao}
            WHERE codigo = 'TIPO_DEFICIENCIA'
            """);

    private async Task AplicarNovamenteAsync()
    {
        TornaTipoDeDeficienciaDeVariosValores migration = new();
        IMigrationsSqlGenerator gerador = _contexto.GetService<IMigrationsSqlGenerator>();
        foreach (MigrationCommand comando in gerador.Generate(migration.UpOperations))
        {
            await ExecutarSqlAsync(comando.CommandText);
        }
    }

    private async Task<int> ExecutarSqlAsync(string sql)
    {
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        return await comando.ExecuteNonQueryAsync();
    }

    private Task<string[]> LerConteudosAsync() => LerStringsAsync("""
        SELECT conteudo::text FROM configuracao.modelos_formulario WHERE codigo IN ('A','B','C','D') ORDER BY codigo
        """);

    private Task<string[]> LerEstadoAsync() => LerStringsAsync("""
        SELECT codigo || ':' || xmin::text || ':' || conteudo::text FROM configuracao.modelos_formulario WHERE codigo IN ('A','B','C','D')
        UNION ALL SELECT codigo || ':' || xmin::text || ':' || quantidade_de_valores || ':' || nome || ':' || descricao
        FROM configuracao.dados_do_candidato WHERE codigo = 'TIPO_DEFICIENCIA' ORDER BY 1
        """);

    private async Task<string[]> LerStringsAsync(string sql)
    {
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        List<string> valores = [];
        while (await leitor.ReadAsync()) { valores.Add(leitor.GetString(0)); }
        return [.. valores];
    }

    private async Task<(string Quantidade, string Nome, string Descricao)> LerCatalogoAsync()
    {
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT quantidade_de_valores, nome, descricao FROM configuracao.dados_do_candidato WHERE codigo = 'TIPO_DEFICIENCIA'", conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().BeTrue();
        return (leitor.GetString(0), leitor.GetString(1), leitor.GetString(2));
    }

    private async Task<List<(string Codigo, string Tipo, string Rotulo, string Ajuda)>> LerCamposAsync()
    {
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("""
            SELECT codigo, campo->>'tipoDeCampo', campo->>'rotulo', campo->>'ajuda'
            FROM configuracao.modelos_formulario m
            CROSS JOIN LATERAL jsonb_path_query(m.conteudo, 'strict $.** ? (@.codigoDoDado == "TIPO_DEFICIENCIA")') campo
            WHERE codigo IN ('A','B','C','D') ORDER BY codigo, campo->>'rotulo'
            """, conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        List<(string, string, string, string)> campos = [];
        while (await leitor.ReadAsync()) { campos.Add((leitor.GetString(0), leitor.GetString(1), leitor.GetString(2), leitor.GetString(3))); }
        return campos;
    }
}
