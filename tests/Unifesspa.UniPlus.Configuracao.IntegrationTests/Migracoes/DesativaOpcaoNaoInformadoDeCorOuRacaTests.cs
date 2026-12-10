namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class DesativaOpcaoNaoInformadoDeCorOuRacaTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("DesativaOpcaoNaoInformadoDeCorOuRaca");

    public Task InitializeAsync() => _banco.InitializeAsync();

    public Task DisposeAsync() => _banco.DisposeAsync();

    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migrar_OpcaoAtiva_DesativaSemApagarEPreservaOutrasOpcoes()
    {
        string[] antes = await LerOpcoesAsync();
        antes.Should().Contain("NAO_INFORMADO:true").And.HaveCount(6);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerOpcoesAsync()).Should().Equal("BRANCA:true", "PRETA:true", "PARDA:true",
            "AMARELA:true", "INDIGENA:true", "NAO_INFORMADO:false");
        (await LerPreferenciasAsync()).Should().Equal("IDENTIDADE_GENERO:true", "ORIENTACAO_SEXUAL:true");
    }

    [Fact]
    public async Task Migrar_OpcaoJaInativa_MantemOpcaoInativa()
    {
        await _banco.ExecutarSqlAsync("""
            UPDATE configuracao.opcoes_dos_dados o SET ativo = false
            FROM configuracao.dados_do_candidato d
            WHERE o.dado_do_candidato_id = d.id AND d.codigo = 'COR_RACA' AND o.codigo = 'NAO_INFORMADO'
            """);
        string[] antes = await LerOpcoesAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerOpcoesAsync()).Should().Equal(antes);
        antes.Should().Contain("NAO_INFORMADO:false");
    }

    [Fact]
    public async Task Migrar_OpcaoComOutroIdentificador_DesativaOpcao()
    {
        int alteradas = await _banco.ExecutarSqlAsync("""
            UPDATE configuracao.opcoes_dos_dados o SET id = 'fa70d000-0000-7000-8000-000000000999'
            FROM configuracao.dados_do_candidato d
            WHERE o.dado_do_candidato_id = d.id AND d.codigo = 'COR_RACA' AND o.codigo = 'NAO_INFORMADO'
            """);
        alteradas.Should().Be(1);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerOpcoesAsync()).Should().Contain("NAO_INFORMADO:false");
    }

    [Fact]
    public async Task Reverter_OpcaoInativa_MantemOpcaoInativaSemApagarOpcoes()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        string[] antes = await LerOpcoesAsync();
        antes.Should().HaveCount(6).And.Contain("NAO_INFORMADO:false");
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerOpcoesAsync()).Should().Equal(antes);
    }

    private Task<string[]> LerOpcoesAsync() => _banco.LerStringsAsync("""
        SELECT o.codigo || ':' || o.ativo::text FROM configuracao.opcoes_dos_dados o
        JOIN configuracao.dados_do_candidato d ON d.id = o.dado_do_candidato_id
        WHERE d.codigo = 'COR_RACA' ORDER BY o.ordem
        """);

    private Task<string[]> LerPreferenciasAsync() => _banco.LerStringsAsync("""
        SELECT d.codigo || ':' || o.ativo::text FROM configuracao.opcoes_dos_dados o
        JOIN configuracao.dados_do_candidato d ON d.id = o.dado_do_candidato_id
        WHERE d.codigo IN ('IDENTIDADE_GENERO', 'ORIENTACAO_SEXUAL') AND o.codigo = 'PREFIRO_NAO_INFORMAR'
        ORDER BY d.codigo
        """);
}
