namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>A migration da idade no envio da habilitação no banco sem o dado, com o mesmo dado já cadastrado e com outro no código dele.</summary>
public sealed class AcrescentaAIdadeNoEnvioDaHabilitacaoTests : IAsyncLifetime, IDisposable
{
    private const string Anterior = "20261225160000_AcrescentaAsRegrasDaSegundaOpcaoAoCatalogo";
    private const string Atual = "20261225180000_AcrescentaAIdadeNoEnvioDaHabilitacao";
    private const string Codigo = "IDADE_NO_ENVIO_DA_HABILITACAO";

    /// <summary>As colunas da linha semeada que não vêm da semente do código.</summary>
    private const string ColunasFixas = """
        {"ativo":true,"tipo":"NUMERICO","origem":"CALCULADO","quantidade_de_valores":"VALOR_UNICO","escopo":"CANDIDATO",
         "fase_de_disponibilidade":"HABILITACAO","fonte_do_valor":"ATRIBUTO_CANDIDATO:IDADE_NO_ENVIO_DA_HABILITACAO",
         "fonte_das_opcoes":null,"formato":null,"componente_exibicao":null,"regras_padrao":[],"semeado_pelo_sistema":true,
         "classificacao_protecao":"PESSOAL","hipotese_legal":"CUMPRIMENTO_OBRIGACAO_LEGAL",
         "created_at":"2026-01-01T00:00:00+00:00","created_by":null,"updated_at":null,"updated_by":null,
         "protecao_situacao":"PENDENTE","protecao_ciclo":1,"protecao_manifestacao_desfavoravel":false,"protecao_manifestacoes_no_ciclo":0,
         "protecao_solicitada_em":null,"protecao_solicitada_por":null,"protecao_decidida_em":null,"protecao_decidida_por":null,
         "protecao_recomendada":null,"protecao_justificativa":null,"protecao_aceita_em":null,"protecao_aceita_por":null,"protecao_manifestada_em":null}
        """;

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private MonolitoDbContext _contexto = null!;

    private IMigrator Migrador => _contexto.GetService<IMigrator>();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _contexto = new MonolitoDbContext(new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options);
        await PreRequisitosDoBanco.AplicarAsync(_contexto);
        await Migrador.MigrateAsync(Anterior);
    }

    public async Task DisposeAsync()
    {
        await _contexto.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public void Dispose() => _contexto?.Dispose();

    [Fact(DisplayName = "Sem o dado no banco, a migration grava a linha inteira como a semente define, com a proteção pendente")]
    public async Task Migrar_SemODado_GravaALinhaDaSemente()
    {
        DadoCandidatoSeedItem semente = DadoCandidatoSeed.Itens.Single(static dado => dado.Codigo == Codigo);

        await Migrador.MigrateAsync(Atual);

        ConferirLinha(await LerAsync(), LinhaDaSemente(semente));
    }

    [Fact(DisplayName = "Com o mesmo dado já cadastrado, a migration só o marca como do sistema e mantém todo o resto da linha")]
    public async Task Migrar_ComAMesmaDefinicao_MantemOQueFoiCadastrado()
    {
        await CadastrarAsync("PESSOAL");
        JsonObject esperada = await LerAsync();
        esperada["semeado_pelo_sistema"]!.GetValue<bool>().Should().BeFalse();
        esperada["semeado_pelo_sistema"] = true;

        await Migrador.MigrateAsync(Atual);

        ConferirLinha(await LerAsync(), esperada);
    }

    [Fact(DisplayName = "Com outra definição no mesmo código, a migration falha, manda preservar o cadastro e não muda a linha")]
    public async Task Migrar_ComOutraDefinicao_FalhaSemGravar()
    {
        await CadastrarAsync("SENSIVEL");
        JsonObject antes = await LerAsync();

        Func<Task> migrar = () => Migrador.MigrateAsync(Atual);

        (await migrar.Should().ThrowAsync<PostgresException>()).Which.MessageText.Should().Be(
            $"O dado {Codigo} já existe no catálogo com outra definição. Preserve o cadastro existente, que pode já ser citado por processos, "
            + "e dê outro código ao dado novo do sistema (ADR-0136).");
        ConferirLinha(await LerAsync(), antes);
        (await _contexto.Database.GetAppliedMigrationsAsync()).Should().EndWith(Anterior);
    }

    [Fact(DisplayName = "Desfazer a migration mantém o dado, e aplicá-la de novo não o altera")]
    public async Task Migrar_DeNovoDepoisDeDesfazer_MantemODado()
    {
        await Migrador.MigrateAsync(Atual);
        JsonObject antes = await LerAsync();

        await Migrador.MigrateAsync(Anterior);
        ConferirLinha(await LerAsync(), antes);
        await Migrador.MigrateAsync(Atual);

        ConferirLinha(await LerAsync(), antes);
    }

    // As colunas do banco entram todas na comparação: a que faltar de um dos lados também reprova.
    private static void ConferirLinha(JsonObject linha, JsonObject esperada) => EmOrdem(linha).Should().Be(EmOrdem(esperada));

    private static string EmOrdem(JsonObject linha) =>
        string.Join('\n', linha.OrderBy(static coluna => coluna.Key, StringComparer.Ordinal).Select(static coluna => $"{coluna.Key}={coluna.Value?.ToJsonString() ?? "null"}"));

    private static JsonObject LinhaDaSemente(DadoCandidatoSeedItem semente)
    {
        JsonObject linha = JsonNode.Parse(ColunasFixas)!.AsObject();
        linha["id"] = semente.Id;
        linha["codigo"] = semente.Codigo;
        linha["nome"] = semente.Nome;
        linha["descricao"] = semente.Descricao;
        linha["finalidade_tratamento"] = semente.FinalidadeTratamento;
        return linha;
    }

    private Task<int> CadastrarAsync(string classificacao) => _contexto.Database.ExecuteSqlInterpolatedAsync($"""
        INSERT INTO configuracao.dados_do_candidato
            (id, codigo, nome, descricao, tipo, origem, quantidade_de_valores, fonte_do_valor, escopo,
             fase_de_disponibilidade, classificacao_protecao, finalidade_tratamento, hipotese_legal,
             semeado_pelo_sistema, ativo, created_at, created_by, updated_at, updated_by, regras_padrao,
             protecao_situacao, protecao_ciclo, protecao_manifestacao_desfavoravel, protecao_manifestacoes_no_ciclo,
             protecao_solicitada_em, protecao_solicitada_por, protecao_decidida_em, protecao_decidida_por)
        VALUES ('fa700000-0000-7000-8000-000000000099', {Codigo}, 'Nome editado', 'Descrição editada',
            'NUMERICO', 'CALCULADO', 'VALOR_UNICO', 'ATRIBUTO_CANDIDATO:IDADE_NO_ENVIO_DA_HABILITACAO', 'CANDIDATO',
            'HABILITACAO', {classificacao}, 'Conferir os documentos exigidos por idade, como o título de eleitor, a quitação eleitoral e o documento militar.', 'CUMPRIMENTO_OBRIGACAO_LEGAL',
            false, true, '2026-02-01 00:00:00+00', 'conta-que-cadastrou', '2026-02-02 00:00:00+00', 'conta-que-editou', '[]'::jsonb,
            'APROVADA', 2, false, 0, '2026-02-03 00:00:00+00', 'conta-que-solicitou', '2026-02-04 00:00:00+00', 'conta-que-aprovou')
        """);

    private async Task<JsonObject> LerAsync()
    {
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(
            "SET TIME ZONE 'UTC'; SELECT to_jsonb(dado)::text FROM configuracao.dados_do_candidato dado WHERE codigo = 'IDADE_NO_ENVIO_DA_HABILITACAO'", conexao);
        return JsonNode.Parse((string)(await comando.ExecuteScalarAsync())!)!.AsObject();
    }
}
