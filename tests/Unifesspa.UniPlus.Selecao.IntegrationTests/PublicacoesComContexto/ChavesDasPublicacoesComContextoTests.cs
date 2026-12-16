namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Npgsql;

public sealed class ChavesDasPublicacoesComContextoTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    [Fact]
    public Task Extensao_AtoDeOutroProcesso_ERecusado() => ConferirReferenciaDeOutroProcessoAsync("ato");

    [Fact]
    public Task Extensao_VersaoDeOutroProcesso_ERecusada() => ConferirReferenciaDeOutroProcessoAsync("versao");

    [Fact]
    public Task Extensao_BancaDeOutroProcesso_ERecusada() => ConferirReferenciaDeOutroProcessoAsync("banca");

    private async Task ConferirReferenciaDeOutroProcessoAsync(string referencia)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto primeiro = new();
        CenarioDasPublicacoesComContexto segundo = new();
        await primeiro.PrepararAsync(conexao);
        await segundo.PrepararAsync(conexao);
        Guid ato = Guid.NewGuid();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, (referencia == "ato" ? segundo : primeiro).InserirAto(ato));
        string sql = primeiro.InserirPublicacao(ato, referencia == "banca" ? segundo.Banca : null);
        if (referencia == "versao")
        {
            sql = sql.Replace(primeiro.Versao.ToString(), segundo.Versao.ToString(), StringComparison.Ordinal);
        }
        await ConferirRecusaAsync(conexao, primeiro, sql, $"fk_publicacoes_com_contexto_{referencia}");
    }

    [Fact]
    public Task Antecessora_DeOutraBanca_ERecusada() => ConferirAntecessoraAsync("banca");

    [Fact]
    public Task Antecessora_DeOutraChamada_ERecusada() => ConferirAntecessoraAsync("chamada");

    [Fact]
    public Task Antecessora_DeOutroItem_ERecusada() => ConferirAntecessoraAsync("item");

    [Fact]
    public Task Antecessora_DeOutraForma_ERecusada() => ConferirAntecessoraAsync("forma");

    [Fact]
    public Task Antecessora_ConsolidadaParaBanca_ERecusada() => ConferirAntecessoraAsync("forma_inversa");

    [Fact]
    public async Task Antecessora_DeOutroProcesso_ERecusada()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto primeiro = new();
        CenarioDasPublicacoesComContexto segundo = new();
        await primeiro.PrepararAsync(conexao);
        await segundo.PrepararAsync(conexao);
        Guid anterior = Guid.NewGuid();
        Guid ato = Guid.NewGuid();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, segundo.InserirAto(anterior) + segundo.InserirPublicacao(anterior));
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, primeiro.InserirAto(ato));
        string sql = primeiro.InserirPublicacao(ato, ciclo: 2).Replace(", NULL);", $", '{anterior}');", StringComparison.Ordinal);
        await ConferirRecusaAsync(conexao, primeiro, sql, "fk_publicacoes_com_contexto_antecessora");
    }

    private async Task ConferirAntecessoraAsync(string diferenca)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid primeira = Guid.NewGuid();
        Guid segunda = Guid.NewGuid();
        Guid outraBanca = Guid.NewGuid();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, $"INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, filtro_de_modalidades_declarado) VALUES ('{outraBanca}', '{cenario.Processo}', 'outra', 'FASE', false)");
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(primeira) + cenario.InserirPublicacao(primeira, diferenca == "forma_inversa" ? null : cenario.Banca) + cenario.InserirAto(segunda));
        string sql = cenario.InserirPublicacao(segunda, diferenca == "forma" ? null : diferenca == "banca" ? outraBanca : cenario.Banca, 2).Replace(", NULL);", $", '{primeira}');", StringComparison.Ordinal);
        sql = AlterarOcorrencia(sql, cenario, diferenca);
        await ConferirRecusaAsync(conexao, cenario, sql, diferenca == "banca" ? "fk_publicacoes_com_contexto_antecessora_banca" : "fk_publicacoes_com_contexto_antecessora", diferenca == "forma_inversa" ? "fk_publicacoes_com_contexto_antecessora_banca" : null);
    }

    private static string AlterarOcorrencia(string sql, CenarioDasPublicacoesComContexto cenario, string diferenca)
    {
        if (diferenca == "chamada")
        {
            sql = sql.Replace(cenario.Chamada.ToString(), Guid.NewGuid().ToString(), StringComparison.Ordinal);
        }
        if (diferenca == "item")
        {
            sql = sql.Replace(cenario.Item, $"fase:{Guid.NewGuid()}|RESULTADO|PRELIMINAR", StringComparison.Ordinal);
        }
        return sql;
    }

    [Fact]
    public Task Composicao_PreliminarDeOutraChamada_ERecusada() => ConferirComposicaoAsync("chamada");

    [Fact]
    public Task Composicao_PreliminarComPapelDefinitivo_ERecusada() => ConferirComposicaoAsync("preliminar");

    [Fact]
    public Task Composicao_DefinitivoComPapelPreliminar_ERecusada() => ConferirComposicaoAsync("definitivo");

    [Fact]
    public async Task Composicao_PreliminarDeOutroProcesso_ERecusada()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto primeiro = new();
        CenarioDasPublicacoesComContexto segundo = new();
        await primeiro.PrepararAsync(conexao);
        await segundo.PrepararAsync(conexao);
        Guid preliminar = Guid.NewGuid();
        Guid definitivo = Guid.NewGuid();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, segundo.InserirAto(preliminar) + segundo.InserirPublicacao(preliminar));
        string publicacao = primeiro.InserirPublicacao(definitivo).Replace("|PRELIMINAR", "|DEFINITIVO", StringComparison.Ordinal);
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, primeiro.InserirAto(definitivo) + publicacao);
        string sql = $"INSERT INTO selecao.preliminares_do_definitivo (ato_definitivo_id, ato_preliminar_id, processo_seletivo_id, chamada_id) VALUES ('{definitivo}', '{preliminar}', '{primeiro.Processo}', '{primeiro.Chamada}')";
        await ConferirRecusaAsync(conexao, primeiro, sql, "fk_preliminares_do_definitivo_preliminar");
    }

    private async Task ConferirComposicaoAsync(string diferenca)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid preliminar = Guid.NewGuid();
        Guid definitivo = Guid.NewGuid();
        string primeira = cenario.InserirPublicacao(preliminar);
        string segunda = cenario.InserirPublicacao(definitivo).Replace("|PRELIMINAR", "|DEFINITIVO", StringComparison.Ordinal);
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(preliminar) + primeira + cenario.InserirAto(definitivo) + segunda);
        Guid pontaPreliminar = diferenca == "preliminar" ? definitivo : preliminar;
        Guid pontaDefinitiva = diferenca == "definitivo" ? preliminar : definitivo;
        Guid chamada = diferenca == "chamada" ? Guid.NewGuid() : cenario.Chamada;
        string sql = $"INSERT INTO selecao.preliminares_do_definitivo (ato_definitivo_id, ato_preliminar_id, processo_seletivo_id, chamada_id) VALUES ('{pontaDefinitiva}', '{pontaPreliminar}', '{cenario.Processo}', '{chamada}')";
        await ConferirRecusaAsync(conexao, cenario, sql, $"fk_preliminares_do_definitivo_{(diferenca == "definitivo" ? "definitivo" : "preliminar")}");
    }

    private static async Task ConferirRecusaAsync(NpgsqlConnection conexao, CenarioDasPublicacoesComContexto cenario, string sql, string restricao, string? outraRestricao = null)
    {
        long atos = await cenario.ContarAsync(conexao, "atos_do_processo");
        long publicacoes = await cenario.ContarAsync(conexao, "publicacoes_com_contexto");
        long composicoes = await cenario.ContarAsync(conexao, "preliminares_do_definitivo");
        Func<Task> executar = () => CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, sql);
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("23503");
        erro.ConstraintName.Should().BeOneOf(restricao, outraRestricao);
        (await cenario.ContarAsync(conexao, "atos_do_processo")).Should().Be(atos);
        (await cenario.ContarAsync(conexao, "publicacoes_com_contexto")).Should().Be(publicacoes);
        (await cenario.ContarAsync(conexao, "preliminares_do_definitivo")).Should().Be(composicoes);
    }
}
