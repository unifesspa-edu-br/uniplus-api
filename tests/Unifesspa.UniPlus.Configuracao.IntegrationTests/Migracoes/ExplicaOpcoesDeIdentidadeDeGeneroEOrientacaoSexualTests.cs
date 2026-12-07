namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class ExplicaOpcoesDeIdentidadeDeGeneroEOrientacaoSexualTests : IAsyncLifetime, IDisposable
{
    private const string OpcoesAlvo = """
        ((d.codigo = 'IDENTIDADE_GENERO' AND o.codigo IN ('PESSOA_CIS', 'PESSOA_TRANSGENERO', 'TRAVESTI', 'TRANSEXUAL', 'PESSOA_NAO_BINARIA'))
            OR (d.codigo = 'ORIENTACAO_SEXUAL' AND o.codigo IN ('HETEROSSEXUAL', 'HOMOSSEXUAL', 'BISSEXUAL', 'ASSEXUAL', 'PANSEXUAL')))
        """;
    private static readonly Guid IdIdentidade = DadoCandidatoSeed.Itens.Single(static d => d.Codigo == "IDENTIDADE_GENERO").Id;
    private static readonly Guid IdOrientacao = DadoCandidatoSeed.Itens.Single(static d => d.Codigo == "ORIENTACAO_SEXUAL").Id;
    private readonly BancoParadoNaMigrationAnterior _banco = new("ExplicaOpcoesDeIdentidadeDeGeneroEOrientacaoSexual");

    public Task InitializeAsync() => _banco.InitializeAsync();

    public Task DisposeAsync() => _banco.DisposeAsync();

    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migrar_PaiComOutroIdentificador_PreencheDezTextosEPreservaDemaisLinhas()
    {
        _banco.Atual.Should().Be("20261207152535_ExplicaOpcoesDeIdentidadeDeGeneroEOrientacaoSexual");
        _banco.Anterior.Should().Be("20261207152118_TrocaPerguntaDoParentescoDaComposicaoFamiliar");
        await SubstituirIdentificadorDoPaiAsync();
        string[] antes = await LerTodasAsOpcoesComOrientacoesAlvoOmitidasAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerTodasAsOpcoesComOrientacoesAlvoOmitidasAsync()).Should().Equal(antes);
        (await LerOrientacoesAlvoAsync()).Should().Equal(OrientacoesEsperadas());
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerTodasAsOpcoesComOrientacoesAlvoOmitidasAsync()).Should().Equal(antes);
        (await LerOrientacoesAlvoAsync()).Should().OnlyContain(static texto => texto.EndsWith(":<nulo>", StringComparison.Ordinal));
    }

    private Task<int> SubstituirIdentificadorDoPaiAsync() => _banco.ExecutarSqlAsync($$"""
        UPDATE configuracao.dados_do_candidato SET codigo = 'IDENTIDADE_TEMP' WHERE codigo = 'IDENTIDADE_GENERO';
        INSERT INTO configuracao.dados_do_candidato
        SELECT (jsonb_populate_record(NULL::configuracao.dados_do_candidato,
            to_jsonb(d) || '{"id":"fa700000-0000-7000-8000-000000000999","codigo":"IDENTIDADE_GENERO"}'::jsonb)).*
        FROM configuracao.dados_do_candidato d WHERE d.codigo = 'IDENTIDADE_TEMP';
        UPDATE configuracao.opcoes_dos_dados SET dado_do_candidato_id = 'fa700000-0000-7000-8000-000000000999'
        WHERE dado_do_candidato_id = '{{IdIdentidade}}';
        """);

    private static string[] OrientacoesEsperadas()
    {
        Guid[] pais = [IdIdentidade, IdOrientacao];
        string[] esperadas = [.. DadoValorDominioSeed.Itens.Where(o => pais.Contains(o.DadoCandidatoId) && o.Orientacao is not null)
            .Select(static o => $"{o.Codigo}:{o.Orientacao}").Order(StringComparer.Ordinal)];
        esperadas.Should().HaveCount(10);
        return esperadas;
    }

    private Task<string[]> LerOrientacoesAlvoAsync() => _banco.LerStringsAsync($"""
        SELECT o.codigo || ':' || coalesce(o.orientacao, '<nulo>') FROM configuracao.opcoes_dos_dados o
        JOIN configuracao.dados_do_candidato d ON d.id = o.dado_do_candidato_id
        WHERE {OpcoesAlvo}
        ORDER BY o.codigo COLLATE "C"
        """);

    private Task<string[]> LerTodasAsOpcoesComOrientacoesAlvoOmitidasAsync() => _banco.LerStringsAsync($"""
        SELECT (CASE WHEN {OpcoesAlvo}
            THEN to_jsonb(o) - 'orientacao' ELSE to_jsonb(o) END)::text
        FROM configuracao.opcoes_dos_dados o JOIN configuracao.dados_do_candidato d ON d.id = o.dado_do_candidato_id
        ORDER BY o.id
        """);

    [Fact]
    public async Task Migrar_OrientacoesNulasEEditadas_PreservaOutrasColunasEEdicao()
    {
        await EditarOrientacaoAsync("PESSOA_CIS", "Texto próprio");
        string[] antes = await LerColunasDasOpcoesAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerColunasDasOpcoesAsync()).Should().Equal(antes);
        string[] textos = await LerOrientacoesAsync();
        textos.Should().Contain("PESSOA_CIS:Texto próprio");
        textos.Should().Contain("TRAVESTI:Pessoa do sexo masculino que usa roupas e adota formas de expressão de gênero feminino, mas que não necessariamente deseja mudar suas características primárias.");
        textos.Count(t => t.EndsWith(":<nulo>", StringComparison.Ordinal)).Should().Be(2);
        string[] estado = await LerEstadoDasOpcoesAsync();
        await _banco.AplicarNovamenteAsync(new ExplicaOpcoesDeIdentidadeDeGeneroEOrientacaoSexual());
        (await LerEstadoDasOpcoesAsync()).Should().Equal(estado);
    }

    [Fact]
    public async Task Reverter_OrientacoesOriginaisEEditadas_ApagaSomenteTextoOriginal()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await EditarOrientacaoAsync("PESSOA_CIS", "Texto próprio");
        string[] antes = await LerColunasDasOpcoesAsync();
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerColunasDasOpcoesAsync()).Should().Equal(antes);
        string[] textos = await LerOrientacoesAsync();
        textos.Should().Contain("PESSOA_CIS:Texto próprio");
        textos.Count(t => t.EndsWith(":<nulo>", StringComparison.Ordinal)).Should().Be(11);
    }

    private Task<int> EditarOrientacaoAsync(string codigo, string texto) => _banco.ExecutarSqlAsync(
        $"UPDATE configuracao.opcoes_dos_dados SET orientacao = '{texto}' WHERE codigo = '{codigo}' AND dado_do_candidato_id = '{IdIdentidade}'");

    private Task<string[]> LerColunasDasOpcoesAsync() => _banco.LerStringsAsync($"""
        SELECT (to_jsonb(o) - 'orientacao')::text FROM configuracao.opcoes_dos_dados o
        WHERE dado_do_candidato_id IN ('{IdIdentidade}', '{IdOrientacao}') ORDER BY dado_do_candidato_id, codigo
        """);

    private Task<string[]> LerOrientacoesAsync() => _banco.LerStringsAsync($"""
        SELECT codigo || ':' || coalesce(orientacao, '<nulo>') FROM configuracao.opcoes_dos_dados
        WHERE dado_do_candidato_id IN ('{IdIdentidade}', '{IdOrientacao}') ORDER BY dado_do_candidato_id, codigo
        """);

    private Task<string[]> LerEstadoDasOpcoesAsync() => _banco.LerStringsAsync($"""
        SELECT xmin::text || ':' || to_jsonb(o)::text FROM configuracao.opcoes_dos_dados o
        WHERE dado_do_candidato_id IN ('{IdIdentidade}', '{IdOrientacao}') ORDER BY dado_do_candidato_id, codigo
        """);
}
