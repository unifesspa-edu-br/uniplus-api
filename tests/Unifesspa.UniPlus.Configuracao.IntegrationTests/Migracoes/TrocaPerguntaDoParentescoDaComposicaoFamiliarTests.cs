namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class TrocaPerguntaDoParentescoDaComposicaoFamiliarTests : IAsyncLifetime, IDisposable
{
    private const string Antigo = "Parentesco com você";
    private const string Novo = "Vínculo com você";
    private readonly BancoParadoNaMigrationAnterior _banco = new("TrocaPerguntaDoParentescoDaComposicaoFamiliar");

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        _banco.Atual.Should().Be("20261207152118_TrocaPerguntaDoParentescoDaComposicaoFamiliar");
        _banco.Anterior.Should().Be("20261207151713_IgualaTamanhoDasCopiasAoCadastroDeOrigem");
    }

    public Task DisposeAsync() => _banco.DisposeAsync();

    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migrar_ModelosComRotulosOriginaisEEditados_AlteraSomenteRotulosOriginais()
    {
        await InserirModelosAsync();
        string[] antes = await LerModelosAsync();
        string estadoEditado = (await LerEstadoDosModelosAsync())[1];
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerEstadoDosModelosAsync())[1].Should().Be(estadoEditado);
        string[] depois = await LerModelosAsync();
        depois.Should().Equal(antes[0].Replace(Antigo, Novo, StringComparison.Ordinal), antes[1]);
        await _banco.AplicarNovamenteAsync(new TrocaPerguntaDoParentescoDaComposicaoFamiliar());
        (await LerModelosAsync()).Should().Equal(depois);
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerModelosAsync()).Should().Equal(antes);
    }

    [Fact]
    public async Task Migrar_ModelosNovamente_NaoRegravaLinhas()
    {
        await InserirModelosAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        string[] antes = await LerEstadoDosModelosAsync();
        await _banco.AplicarNovamenteAsync(new TrocaPerguntaDoParentescoDaComposicaoFamiliar());
        (await LerEstadoDosModelosAsync()).Should().Equal(antes);
    }

    [Fact]
    public async Task Migrar_RascunhosComRotulosOriginaisEEditados_AtualizaSomenteRascunhoAlterado()
    {
        await InserirRascunhosAsync();
        string[] antes = await LerRascunhosAsync();
        string estadoEditado = (await LerEstadoDosRascunhosAsync())[1];
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerEstadoDosRascunhosAsync())[1].Should().Be(estadoEditado);
        string[] depois = await LerRascunhosAsync();
        depois.Should().Equal(antes[0].Replace(Antigo, Novo, StringComparison.Ordinal).Replace("A:7:", "A:8:", StringComparison.Ordinal), antes[1]);
        string[] estado = await LerEstadoDosRascunhosAsync();
        await _banco.AplicarNovamenteAsync(new TrocaPerguntaDoParentescoDaComposicaoFamiliar());
        (await LerEstadoDosRascunhosAsync()).Should().Equal(estado);
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerRascunhosAsync()).Should().Equal(antes[0].Replace("A:7:", "A:9:", StringComparison.Ordinal), antes[1]);
    }

    [Fact]
    public async Task Migrar_RascunhosComEstruturasIncompletas_NaoAlteraNemFalha()
    {
        await InserirRascunhosIncompletosAsync();
        string[] antes = await LerEstadoDosRascunhosIncompletosAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerEstadoDosRascunhosIncompletosAsync()).Should().Equal(antes);
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerEstadoDosRascunhosIncompletosAsync()).Should().Equal(antes);
    }

    [Fact]
    public async Task Migrar_TextoAntigoEmOutrosCampos_AlteraSomenteOCaminhoDoRotulo()
    {
        await InserirModeloComTextoEmOutrosCamposAsync();
        JsonNode esperado = JsonNode.Parse((await LerModelosAsync())[0])!;
        esperado["grupos"]![0]!["subitens"]![0]!["rotulo"] = Novo;
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        JsonNode.DeepEquals(JsonNode.Parse((await LerModelosAsync())[0]), esperado).Should().BeTrue();
    }

    [Fact]
    public async Task Migrar_RotuloNovoPreexistente_NaoGravaNoUpEReverteNoDown()
    {
        await InserirModelosAsync();
        await InserirRascunhosAsync();
        await PrepararRotulosNovosAsync();
        string modelo = (await LerEstadoDosModelosAsync())[1];
        string rascunho = (await LerEstadoDosRascunhosAsync())[1];
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerEstadoDosModelosAsync())[1].Should().Be(modelo);
        (await LerEstadoDosRascunhosAsync())[1].Should().Be(rascunho);
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await LerRotulosNovosRevertidosAsync()).Should().Equal(Antigo, Antigo);
    }

    private Task<int> InserirRascunhosIncompletosAsync() => _banco.ExecutarSqlAsync("""
        INSERT INTO selecao.rascunhos_processos_seletivos (id, revisao, unidade_administradora_origem_id, documento, nome, created_at)
        SELECT gen_random_uuid(), 7, gen_random_uuid(), documento::jsonb, nome, '2026-01-01 00:00:00+00'
        FROM (VALUES
            ('INCOMPLETO_A', '{"formularios":{}}'),
            ('INCOMPLETO_B', '{"formularios":[{}]}'),
            ('INCOMPLETO_C', '{"formularios":[{"grupos":[{"subitens":[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA"}]}]}]}'),
            ('INCOMPLETO_D', '{"formularios":[{"grupos":[{"subitens":[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA","rotulo":null}]}]}]}')
        ) AS rascunhos(nome, documento)
        """);

    private Task<string[]> LerEstadoDosRascunhosIncompletosAsync() => _banco.LerStringsAsync("""
        SELECT nome || ':' || xmin::text || ':' || revisao::text || ':' || documento::text
        FROM selecao.rascunhos_processos_seletivos WHERE nome LIKE 'INCOMPLETO_%' ORDER BY nome
        """);

    private Task<int> InserirModeloComTextoEmOutrosCamposAsync() => _banco.ExecutarSqlAsync("""
        INSERT INTO configuracao.modelos_formulario (id, codigo, nome, serve_a_fase_de_inscricao, obrigatorio, conteudo, ativo, created_at)
        VALUES (gen_random_uuid(), 'TESTE_PARENTESCO_CAMINHO', 'Caminho', false, false,
            '{"grupos":[{"subitens":[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA","rotulo":"Parentesco com você","ajuda":"Parentesco com você"},{"codigoDoDado":"OUTRO","rotulo":"Parentesco com você"}]}]}'::jsonb,
            true, '2026-01-01 00:00:00+00')
        """);

    private Task<int> PrepararRotulosNovosAsync() => _banco.ExecutarSqlAsync("""
        UPDATE configuracao.modelos_formulario SET conteudo = jsonb_set(conteudo, '{grupos,0,subitens,0,rotulo}', '"Vínculo com você"') WHERE codigo = 'TESTE_PARENTESCO_B';
        UPDATE selecao.rascunhos_processos_seletivos SET documento = jsonb_set(documento, '{formularios,0,grupos,0,subitens,0,rotulo}', '"Vínculo com você"') WHERE nome = 'B';
        """);

    private Task<string[]> LerRotulosNovosRevertidosAsync() => _banco.LerStringsAsync("""
        SELECT conteudo #>> '{grupos,0,subitens,0,rotulo}' FROM configuracao.modelos_formulario WHERE codigo = 'TESTE_PARENTESCO_B'
        UNION ALL
        SELECT documento #>> '{formularios,0,grupos,0,subitens,0,rotulo}' FROM selecao.rascunhos_processos_seletivos WHERE nome = 'B'
        """);

    private Task<int> InserirModelosAsync() => _banco.ExecutarSqlAsync("""
        INSERT INTO configuracao.modelos_formulario (id, codigo, nome, serve_a_fase_de_inscricao, obrigatorio, conteudo, ativo, created_at)
        SELECT gen_random_uuid(), codigo, codigo, false, false, conteudo::jsonb, true, '2026-01-01 00:00:00+00'
        FROM (VALUES
            ('TESTE_PARENTESCO_A', '{"grupos":[{"subitens":[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA","rotulo":"Parentesco com você","ajuda":"preservar"},{"codigoDoDado":"OUTRO","rotulo":"Outro texto"}]},{"subitens":[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA","rotulo":"Parentesco com você"}]}],"itens":[]}'),
            ('TESTE_PARENTESCO_B', '{"grupos":[{"subitens":[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA","rotulo":"Texto editado"}]}],"itens":[]}')
        ) AS modelos(codigo, conteudo)
        """);

    private Task<int> InserirRascunhosAsync() => _banco.ExecutarSqlAsync("""
        INSERT INTO selecao.rascunhos_processos_seletivos (id, revisao, unidade_administradora_origem_id, documento, nome, created_at)
        SELECT gen_random_uuid(), 7, gen_random_uuid(), documento::jsonb, nome, '2026-01-01 00:00:00+00'
        FROM (VALUES
            ('A', '{"formularios":[{"grupos":[{"subitens":[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA","rotulo":"Parentesco com você","ajuda":"preservar"},{"codigoDoDado":"OUTRO","rotulo":"Outro texto"}]}]},{"grupos":[{"subitens":[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA","rotulo":"Parentesco com você"}]}]}]}'),
            ('B', '{"formularios":[{"grupos":[{"subitens":[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA","rotulo":"Texto editado"}]}]}]}')
        ) AS rascunhos(nome, documento)
        """);

    private Task<string[]> LerModelosAsync() => _banco.LerStringsAsync("""
        SELECT conteudo::text FROM configuracao.modelos_formulario WHERE codigo LIKE 'TESTE_PARENTESCO_%' ORDER BY codigo
        """);

    private Task<string[]> LerEstadoDosModelosAsync() => _banco.LerStringsAsync("""
        SELECT codigo || ':' || xmin::text || ':' || conteudo::text FROM configuracao.modelos_formulario WHERE codigo LIKE 'TESTE_PARENTESCO_%' ORDER BY codigo
        """);

    private Task<string[]> LerRascunhosAsync() => _banco.LerStringsAsync("""
        SELECT nome || ':' || revisao::text || ':' || documento::text FROM selecao.rascunhos_processos_seletivos WHERE nome IN ('A', 'B') ORDER BY nome
        """);

    private Task<string[]> LerEstadoDosRascunhosAsync() => _banco.LerStringsAsync("""
        SELECT nome || ':' || xmin::text || ':' || revisao::text || ':' || documento::text FROM selecao.rascunhos_processos_seletivos WHERE nome IN ('A', 'B') ORDER BY nome
        """);
}
