namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

/// <summary>As duas regras chegam ao catálogo uma vez só, qualquer que seja a ordem entre esta migration e a que registra o cálculo.</summary>
public sealed class AcrescentaAsRegrasDaSegundaOpcaoAoCatalogoTests : IAsyncLifetime, IDisposable
{
    private const string DoCalculo = "AdicionaORegistroDoCalculoDaClassificacao";
    private const string Processo = """
        INSERT INTO selecao.processos_seletivos
            (id, nome, origem_candidatos, identificador_legivel, tipo_processo_origem_id, tipo_processo_codigo,
             tipo_processo_nome, unidade_administradora_sigla, unidade_administradora_codigo,
             unidade_administradora_identificador_no_endereco_web, unidade_administradora_nome,
             unidade_administradora_tipo, situacao, unidade_administradora_origem_id, localidade_codigo_ibge,
             localidade_nome, localidade_uf, created_at, is_deleted)
        VALUES ('10000000-0000-0000-0000-000000000001', 'Processo', 'INSCRICAO_PROPRIA', 'processo', gen_random_uuid(),
            'PROCESSO', 'Processo', 'UNI', 'UNI', 'uni', 'Unidade', 'OUTRO', 'RASCUNHO', gen_random_uuid(), '1504208',
            'Marabá', 'PA', now(), false);
        """;
    private const string CitacaoDasRegras = """
        INSERT INTO selecao.configuracoes_classificacao
            (id, processo_seletivo_id, regra_calculo_codigo, regra_calculo_versao, regra_calculo_hash,
             regra_ordem_alocacao_codigo, regra_ordem_alocacao_versao, regra_ordem_alocacao_hash, baseado_em_enem, created_at)
        SELECT gen_random_uuid(), '10000000-0000-0000-0000-000000000001', 'CALCULO', 'v1', repeat('a', 64), codigo, versao, hash, false, now()
        FROM selecao.regras_do_catalogo WHERE codigo = 'ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA' AND versao = 'v2';
        INSERT INTO selecao.preenchimentos_das_vagas
            (id, processo_seletivo_id, regra_de_ocupacao_codigo, regra_de_ocupacao_versao, regra_de_ocupacao_hash, regra_do_quadro_codigo,
             regra_do_quadro_versao, regra_do_quadro_hash, regra_do_momento_codigo, regra_do_momento_versao, regra_do_momento_hash, created_at)
        SELECT gen_random_uuid(), '10000000-0000-0000-0000-000000000001', 'OCUPACAO', 'v2', repeat('a', 64), 'QUADRO',
            'v1', repeat('b', 64), codigo, versao, hash, now()
        FROM selecao.regras_do_catalogo WHERE codigo = 'REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO';
        """;
    private readonly BancoParadoNaMigrationAnterior _banco = new(DoCalculo, UniPlusDbContext.EsquemaDaPlataforma);

    private string DoCatalogo => _banco.Contexto.Database.GetMigrations().Single(static migration => migration.EndsWith("_AcrescentaAsRegrasDaSegundaOpcaoAoCatalogo", StringComparison.Ordinal));
    private string AntesDoCatalogo => _banco.Contexto.Database.GetMigrations().TakeWhile(migration => migration != DoCatalogo).Last();

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact(DisplayName = "Com as regras já no catálogo, aplicar e desfazer a migration não muda nada")]
    public async Task Migration_DepoisDaQueRegistraOCalculo_NaoMudaNada()
    {
        await _banco.Migrador.MigrateAsync(AntesDoCatalogo);
        string[] antes = await RegrasAsync();
        antes.Should().HaveCount(2);

        await _banco.Migrador.MigrateAsync(DoCatalogo);
        (await RegrasAsync()).Should().Equal(antes);

        await _banco.Migrador.MigrateAsync(AntesDoCatalogo);
        (await RegrasAsync()).Should().Equal(antes);
    }

    [Fact(DisplayName = "Aplicada primeiro, a migration inclui as regras, e as anteriores a ela que faltavam entram depois sem repetir")]
    public async Task Migration_AntesDaQueRegistraOCalculo_IncluiUmaVezSo()
    {
        (await RegrasAsync()).Should().BeEmpty();
        await AplicarPrimeiroAsync();
        string[] incluidas = await RegrasAsync();
        incluidas.Should().HaveCount(2);

        await _banco.Migrador.MigrateAsync();

        (await RegrasAsync()).Should().Equal(incluidas);
        (await _banco.Contexto.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Desfeita num banco sem processo, a migration retira as regras, e aplicada de novo as inclui outra vez")]
    public async Task Migration_DesfeitaSemProcesso_RetiraAsRegrasEAceitaReaplicar()
    {
        await AplicarPrimeiroAsync();
        string[] incluidas = await RegrasAsync();

        await DesfazerAsync();
        (await RegrasAsync()).Should().BeEmpty();

        await AplicarPrimeiroAsync();
        (await RegrasAsync()).Should().Equal(incluidas).And.HaveCount(2);
    }

    [Theory(DisplayName = "Desfeita num banco com processo, que cite ou não as regras, a migration as conserva")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Migration_DesfeitaComProcesso_ConservaAsRegras(bool cita)
    {
        await AplicarPrimeiroAsync();
        await _banco.ExecutarSqlAsync(Processo);
        if (cita) (await _banco.ExecutarSqlAsync(CitacaoDasRegras)).Should().Be(2);
        string[] incluidas = await RegrasAsync();

        await DesfazerAsync();

        (await _banco.Contexto.Database.GetAppliedMigrationsAsync()).Should().NotContain(DoCatalogo);
        (await RegrasAsync()).Should().Equal(incluidas).And.HaveCount(2);
    }

    [Fact(DisplayName = "Com só uma das regras no catálogo, a migration inclui a que falta e conserva a existente")]
    public async Task Migration_ComUmaDasRegras_IncluiSoAQueFalta()
    {
        await AplicarPrimeiroAsync();
        string[] incluidas = await RegrasAsync();
        await _banco.ExecutarSqlAsync(Processo);
        await DesfazerAsync();
        await _banco.ExecutarSqlAsync("DELETE FROM selecao.regras_do_catalogo WHERE codigo = 'REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO'");

        await AplicarPrimeiroAsync();

        (await RegrasAsync()).Should().Equal(incluidas);
    }

    [Fact(DisplayName = "Regra com definição diferente da esperada recusa a migration sem gravar")]
    public async Task Migration_ComDefinicaoDivergente_RecusaSemGravar()
    {
        await _banco.Migrador.MigrateAsync(AntesDoCatalogo);
        await _banco.ExecutarSqlAsync("UPDATE selecao.regras_do_catalogo SET base_legal = 'Divergente' WHERE codigo = 'REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO'");
        string[] antes = await RegrasAsync();

        await FluentActions.Awaiting(() => _banco.Migrador.MigrateAsync(DoCatalogo)).Should().ThrowAsync<PostgresException>().WithMessage("*divergente*");

        (await RegrasAsync()).Should().Equal(antes);
    }

    private Task<int> DesfazerAsync() => _banco.ExecutarSqlAsync(_banco.Migrador.GenerateScript(DoCatalogo, AntesDoCatalogo));

    private Task<int> AplicarPrimeiroAsync() => _banco.ExecutarSqlAsync(_banco.Migrador.GenerateScript(AntesDoCatalogo, DoCatalogo));

    private Task<string[]> RegrasAsync() => _banco.LerStringsAsync("""
        SELECT to_jsonb(regra)::text FROM selecao.regras_do_catalogo regra
        WHERE (codigo = 'ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA' AND versao = 'v2')
           OR (codigo = 'REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO' AND versao = 'v1') ORDER BY codigo
        """);
}
