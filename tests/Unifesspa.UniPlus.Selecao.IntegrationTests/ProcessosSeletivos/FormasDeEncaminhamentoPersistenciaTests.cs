namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDasFormasDeEncaminhamento;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

/// <summary>A definição da forma de encaminhamento gravada no PostgreSQL: o que se lê dela e o que o banco recusa.</summary>
public sealed class FormasDeEncaminhamentoPersistenciaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Vale a última definição, e a banca sem definição recebe a manual")]
    public async Task ObterEmVigor_UltimaDefinicaoOuManual()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        Guid semDefinicao = Guid.CreateVersion7();
        await DefinirAsync(fixture, processo, FormaDeEncaminhamento.Manual, FormaDeEncaminhamento.Automatica);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        IReadOnlyDictionary<Guid, FormaEmVigor> formas = await Repositorio(contexto, EsperaMaxima).ObterEmVigorAsync(processo.Id, [banca, semDefinicao, banca], default);

        formas.Should().BeEquivalentTo(new Dictionary<Guid, FormaEmVigor>
        {
            [banca] = new(FormaDeEncaminhamento.Automatica, 2),
            [semDefinicao] = FormaEmVigor.SemDefinicao,
        });
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact(DisplayName = "A definição de um processo não aparece na leitura de outro")]
    public async Task Leituras_DeOutroProcesso_NaoAchamADefinicao()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await DefinirAsync(fixture, processo, FormaDeEncaminhamento.Automatica);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        (await Repositorio(contexto, EsperaMaxima).ObterEmVigorAsync(Guid.CreateVersion7(), [banca], default))[banca].Should().Be(FormaEmVigor.SemDefinicao);
        (await Repositorio(contexto, EsperaMaxima).ListarMudancasAsync(Guid.CreateVersion7(), banca, default)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O histórico vem da mais recente à mais antiga, com a forma anterior, a nova, quem definiu e quando")]
    public async Task ListarMudancas_DaMaisRecenteAMaisAntiga()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await DefinirAsync(fixture, processo, FormaDeEncaminhamento.Automatica, FormaDeEncaminhamento.Manual);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        IReadOnlyList<DefinicaoDaFormaDeEncaminhamento> mudancas = await Repositorio(contexto, EsperaMaxima)
            .ListarMudancasAsync(processo.Id, CenarioDeDesignacaoEmBanca.Banca(processo), default);

        mudancas.Select(static mudanca => (mudanca.Numero, mudanca.FormaAnterior, mudanca.Forma)).Should().Equal(
            (2, FormaDeEncaminhamento.Automatica, FormaDeEncaminhamento.Manual), (1, null, FormaDeEncaminhamento.Automatica));
        mudancas.Should().OnlyContain(static mudanca => mudanca.DefinidaPorEmissor == Autora.Emissor
            && mudanca.DefinidaPorContaId == Autora.ContaId && mudanca.DefinidaPorNome == Autora.Nome && mudanca.DefinidaEm == Instante);
    }

    [Theory(DisplayName = "A definição gravada não é alterada, apagada nem esvaziada")]
    [InlineData("UPDATE selecao.formas_de_encaminhamento SET forma = 'MANUAL'")]
    [InlineData("DELETE FROM selecao.formas_de_encaminhamento")]
    [InlineData("TRUNCATE selecao.formas_de_encaminhamento")]
    public async Task DefinicaoGravada_NaoMuda(string instrucao)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await DefinirAsync(fixture, processo, FormaDeEncaminhamento.Automatica);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(instrucao, conexao);

        PostgresException recusa = (await comando.Invoking(static alvo => alvo.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>()).Which;

        recusa.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        recusa.MessageText.Should().Be("A tabela formas_de_encaminhamento é protegida contra esta operação.");
    }

    [Theory(DisplayName = "O banco recusa número, forma anterior e códigos inválidos")]
    [InlineData(0, "MANUAL", "AUTOMATICA", "ck_formas_de_encaminhamento_numero")]
    [InlineData(1, "MANUAL", "AUTOMATICA", "ck_formas_de_encaminhamento_primeira")]
    [InlineData(2, null, "AUTOMATICA", "ck_formas_de_encaminhamento_primeira")]
    [InlineData(2, "MANUAL", "MANUAL", "ck_formas_de_encaminhamento_mudanca")]
    [InlineData(1, null, "OUTRA", "ck_formas_de_encaminhamento_forma")]
    [InlineData(2, "OUTRA", "MANUAL", "ck_formas_de_encaminhamento_forma_anterior")]
    public async Task LinhaInvalida_Recusada(int numero, string? anterior, string forma, string restricao)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);

        (await RecusaAsync(processo.Id, CenarioDeDesignacaoEmBanca.Banca(processo), numero, anterior, forma)).ConstraintName.Should().Be(restricao);
    }

    [Fact(DisplayName = "O banco recusa a segunda definição com o mesmo número")]
    public async Task NumeroRepetido_Recusado()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await DefinirAsync(fixture, processo, FormaDeEncaminhamento.Automatica);

        (await RecusaAsync(processo.Id, CenarioDeDesignacaoEmBanca.Banca(processo), 1, null, "MANUAL"))
            .ConstraintName.Should().Be("ux_formas_de_encaminhamento_banca_numero");
    }

    [Fact(DisplayName = "O banco recusa a definição de banca de outro processo")]
    public async Task BancaDeOutroProcesso_Recusada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        ProcessoSeletivo outro = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);

        (await RecusaAsync(processo.Id, CenarioDeDesignacaoEmBanca.Banca(outro), 1, null, "MANUAL"))
            .ConstraintName.Should().Be("fk_formas_de_encaminhamento_banca");
    }

    [Fact(DisplayName = "A definição não impede retirar a banca, e o registro permanece")]
    public async Task BancaRetirada_MantemADefinicao()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await DefinirAsync(fixture, processo, FormaDeEncaminhamento.Automatica);
        // O banco só confere a retirada no fim da transação, com a identidade e a declaração já ajustadas.
        await using (TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture))
        {
            await CenarioDeDesignacaoEmBanca.RetirarBancaAsync(retirada.Contexto, banca);
            await retirada.ConfirmarAsync();
        }

        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        (await Repositorio(contexto, EsperaMaxima).ListarMudancasAsync(processo.Id, banca, default)).Should().ContainSingle();
    }

    private async Task<PostgresException> RecusaAsync(Guid processo, Guid banca, int numero, string? anterior, string forma)
    {
        Func<Task> inserir = () => InserirAsync(fixture, processo, banca, numero, anterior, forma);

        return (await inserir.Should().ThrowAsync<PostgresException>()).Which;
    }
}
