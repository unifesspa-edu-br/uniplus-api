namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class TornaTipoDeDeficienciaDeVariosValoresTests : IAsyncLifetime, IDisposable
{
    private const string NomeAntigo = "Tipo de deficiência";
    private const string NomeNovo = "Tipos de deficiência";
    private const string DescricaoAntiga = "Tipo de deficiência do candidato com deficiência, entre os do cadastro de tipos de deficiência.";
    private const string DescricaoNova = "Tipos de deficiência do candidato com deficiência, entre os do cadastro de tipos de deficiência.";
    private const string RotuloNovo = "Quais são os seus tipos de deficiência?";
    private const string AjudaNova = "Marque todos os que se aplicam a você. Quem tem deficiência múltipla marca cada uma delas.";
    private readonly BancoParadoNaMigrationAnterior _banco = new("TornaTipoDeDeficienciaDeVariosValores");

    public Task InitializeAsync() => _banco.InitializeAsync();

    public Task DisposeAsync() => _banco.DisposeAsync();

    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migrar_ComItensESubitens_AlteraEscolhasEPreservaTextoPersonalizado()
    {
        await InserirModelosAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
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
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        string[] antes = await LerEstadoAsync();
        await _banco.AplicarNovamenteAsync(new TornaTipoDeDeficienciaDeVariosValores());
        (await LerEstadoAsync()).Should().Equal(antes);
    }

    [Fact]
    public async Task Reverter_AposMigracao_DevolveConteudoECatalogoOriginais()
    {
        await InserirModelosAsync();
        string[] antes = await LerConteudosAsync();
        (string Quantidade, string Nome, string Descricao) catalogo = await LerCatalogoAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerConteudosAsync()).Should().Equal(antes);
        (await LerCatalogoAsync()).Should().Be(catalogo);
    }

    [Theory]
    [InlineData("VALOR_UNICO")]
    [InlineData("VARIOS_VALORES")]
    public async Task Migrar_ComQuantidadeAnteriorOuJaAlterada_AtualizaTextosDaSemente(string quantidade)
    {
        await DefinirCatalogoAsync(quantidade, NomeAntigo, DescricaoAntiga);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerCatalogoAsync()).Should().Be(("VARIOS_VALORES", NomeNovo, DescricaoNova));
    }

    [Theory]
    [InlineData("VALOR_UNICO")]
    [InlineData("VARIOS_VALORES")]
    public async Task Reverter_ComQuantidadeAnteriorOuJaAlterada_RestauraTextosDaSemente(string quantidade)
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await DefinirCatalogoAsync(quantidade, NomeNovo, DescricaoNova);
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerCatalogoAsync()).Should().Be(("VALOR_UNICO", NomeAntigo, DescricaoAntiga));
    }

    [Fact]
    public async Task MigrarEReverter_ComTextosPersonalizados_PreservaCadaTexto()
    {
        await DefinirCatalogoAsync("VALOR_UNICO", "Nome ajustado", "Descrição ajustada");
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerCatalogoAsync()).Should().Be(("VARIOS_VALORES", "Nome ajustado", "Descrição ajustada"));
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerCatalogoAsync()).Should().Be(("VALOR_UNICO", "Nome ajustado", "Descrição ajustada"));
    }

    [Theory]
    [InlineData(NomeAntigo, "Descrição ajustada", NomeNovo, "Descrição ajustada")]
    [InlineData("Nome ajustado", DescricaoAntiga, "Nome ajustado", DescricaoNova)]
    public async Task Migrar_ComUmTextoPersonalizado_AtualizaApenasOTextoDaSemente(
        string nome, string descricao, string nomeEsperado, string descricaoEsperada)
    {
        await DefinirCatalogoAsync("VARIOS_VALORES", nome, descricao);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerCatalogoAsync()).Should().Be(("VARIOS_VALORES", nomeEsperado, descricaoEsperada));
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerCatalogoAsync()).Should().Be(("VALOR_UNICO", nome, descricao));
    }

    private Task<int> InserirModelosAsync() => _banco.ExecutarSqlAsync("""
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
        _banco.Contexto.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE configuracao.dados_do_candidato SET quantidade_de_valores = {quantidade}, nome = {nome}, descricao = {descricao}
            WHERE codigo = 'TIPO_DEFICIENCIA'
            """);

    private Task<string[]> LerConteudosAsync() => _banco.LerStringsAsync("""
        SELECT conteudo::text FROM configuracao.modelos_formulario WHERE codigo IN ('A','B','C','D') ORDER BY codigo
        """);

    private Task<string[]> LerEstadoAsync() => _banco.LerStringsAsync("""
        SELECT codigo || ':' || xmin::text || ':' || conteudo::text FROM configuracao.modelos_formulario WHERE codigo IN ('A','B','C','D')
        UNION ALL SELECT codigo || ':' || xmin::text || ':' || quantidade_de_valores || ':' || nome || ':' || descricao
        FROM configuracao.dados_do_candidato WHERE codigo = 'TIPO_DEFICIENCIA' ORDER BY 1
        """);

    private async Task<(string Quantidade, string Nome, string Descricao)> LerCatalogoAsync()
    {
        await using NpgsqlConnection conexao = new(_banco.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT quantidade_de_valores, nome, descricao FROM configuracao.dados_do_candidato WHERE codigo = 'TIPO_DEFICIENCIA'", conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().BeTrue();
        return (leitor.GetString(0), leitor.GetString(1), leitor.GetString(2));
    }

    private async Task<List<(string Codigo, string Tipo, string Rotulo, string Ajuda)>> LerCamposAsync()
    {
        await using NpgsqlConnection conexao = new(_banco.ConnectionString);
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
