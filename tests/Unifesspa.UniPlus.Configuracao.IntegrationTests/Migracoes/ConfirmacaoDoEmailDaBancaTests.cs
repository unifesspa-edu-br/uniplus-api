namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class ConfirmacaoDoEmailDaBancaTests : IAsyncLifetime, IDisposable
{
    private const string Codigo = "EMAIL_GOOGLE_BANCA";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private MonolitoDbContext _contexto = null!;
    private string _atual = null!;
    private string _anterior = null!;
    private IMigrator Migrador => _contexto.GetService<IMigrator>();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _contexto = new MonolitoDbContext(new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options);
        await PreRequisitosDoBanco.AplicarAsync(_contexto);
        string[] migrations = [.. _contexto.Database.GetMigrations()];
        int indice = Array.FindIndex(migrations, static nome => nome.EndsWith("_ConfirmacaoDoEmailDaBanca", StringComparison.Ordinal));
        indice.Should().BeGreaterThan(0);
        _atual = migrations[indice];
        _anterior = migrations[indice - 1];
        await Migrador.MigrateAsync(_anterior);
    }

    public async Task DisposeAsync()
    {
        await _contexto.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public void Dispose() => _contexto?.Dispose();

    [Fact(DisplayName = "Com o dado aprovado, a migração preserva o cadastro e a aprovação")]
    public async Task Migrar_DadoAprovadoPelaAdministracao_PreservaCadastroEAprovacao()
    {
        await CadastrarAsync("PESSOAL");
        JsonObject antes = await LerAsync();
        antes["protecao_situacao"]!.GetValue<string>().Should().Be("APROVADA");
        (await ConferirAsync()).Should().Be("igual");
        await Migrador.MigrateAsync(_atual);
        antes["semeado_pelo_sistema"] = true;
        JsonNode.DeepEquals(await LerAsync(), antes).Should().BeTrue();
        (await ConferirAsync()).Should().Be("igual");
    }

    [Fact(DisplayName = "Sem o dado, a migração o insere com a proteção pendente")]
    public async Task Migrar_SemODado_InsereComProtecaoPendente()
    {
        (await ConferirAsync()).Should().Be("falta");
        await Migrador.MigrateAsync(_atual);
        JsonObject linha = await LerAsync();
        linha["id"]!.GetValue<string>().Should().Be("fa700000-0000-7000-8000-000000000097");
        linha["protecao_situacao"]!.GetValue<string>().Should().Be("PENDENTE");
        linha["semeado_pelo_sistema"]!.GetValue<bool>().Should().BeTrue();
        (await ConferirAsync()).Should().Be("igual");
    }

    [Fact(DisplayName = "Com classificação diferente, a migração falha sem alterar o banco")]
    public async Task Migrar_ClassificacaoDiferente_FalhaSemAlterarOBanco()
    {
        await CadastrarAsync("SENSIVEL");
        JsonObject antes = await LerAsync();
        (await ConferirAsync()).Should().Be("difere no campo: classificacao_protecao");
        Func<Task> migrar = () => Migrador.MigrateAsync(_atual);
        (await migrar.Should().ThrowAsync<PostgresException>()).Which.MessageText.Should().Contain("classificacao_protecao");
        JsonNode.DeepEquals(await LerAsync(), antes).Should().BeTrue();
        (await _contexto.Database.GetAppliedMigrationsAsync()).Should().EndWith(_anterior);
        (await ConferirAsync()).Should().Be("difere no campo: classificacao_protecao");
    }

    [Fact(DisplayName = "Desfazer a migração mantém o dado cadastrado")]
    public async Task DesfazerMigracao_ComODado_MantemALinha()
    {
        await Migrador.MigrateAsync(_atual);
        JsonObject antes = await LerAsync();
        await Migrador.MigrateAsync(_anterior);
        JsonNode.DeepEquals(await LerAsync(), antes).Should().BeTrue();
    }

    private async Task CadastrarAsync(string classificacao)
    {
        Result<DadoCandidato> criado = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(Codigo, "Nome editado", "Descrição editada"),
            new DefinicaoDoDado(CodigoInformado<TipoDoDado>.Ler("TEXTO"), CodigoInformado<QuantidadeDeValores>.Ler("VALOR_UNICO"),
                CodigoInformado<FonteValoresDado>.Ler(null), CodigoInformado<FormatoTexto>.Ler("EMAIL"), "HABILITACAO",
                CodigoInformado<EscopoDado>.Ler("CANDIDATO"), CodigoInformado<ClassificacaoDeProtecao>.Ler(classificacao),
                "Enviar o convite da sala restrita da banca por videoconferência.", CodigoInformado<HipoteseLegalTratamento>.Ler("CUMPRIMENTO_OBRIGACAO_LEGAL")));
        criado.IsSuccess.Should().BeTrue();
        DadoCandidato dado = criado.Value!;
        dado.SolicitarAprovacaoDaProtecao("solicitante", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)).IsSuccess.Should().BeTrue();
        dado.AprovarProtecao("aprovador", new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero)).IsSuccess.Should().BeTrue();
        _contexto.Set<DadoCandidato>().Add(dado);
        await _contexto.SaveChangesAsync();
    }

    private async Task<JsonObject> LerAsync()
    {
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT to_jsonb(dado)::text FROM configuracao.dados_do_candidato dado WHERE codigo = 'EMAIL_GOOGLE_BANCA'", conexao);
        return JsonNode.Parse((string)(await comando.ExecuteScalarAsync())!)!.AsObject();
    }

    private async Task<string> ConferirAsync()
    {
        string sql = await File.ReadAllTextAsync(Path.Join(AppContext.BaseDirectory, "Migracoes", "conferir-email-banca.sql"));
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        return (string)(await comando.ExecuteScalarAsync())!;
    }
}
