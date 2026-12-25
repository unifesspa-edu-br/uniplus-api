namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoCadastroDasBancas;

/// <summary>O que o banco recusa no cadastro das bancas, mesmo de quem não passa pelo domínio.</summary>
public sealed class CadastroDasBancasRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory(DisplayName = "Dois períodos da mesma banca não coincidem, nem em chamadas diferentes")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(null)]
    public async Task PeriodosSobrepostos_Recusados(int? chamada)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo, Periodo(1, 0, 4));

        PostgresException recusa = await InserirPeriodoAsync(banca, chamada, 3, 5);

        recusa.SqlState.Should().Be(PostgresErrorCodes.ExclusionViolation);
        recusa.ConstraintName.Should().Be("ex_periodos_de_trabalho_da_banca_periodo");
    }

    [Theory(DisplayName = "O período termina depois de começar, e a chamada começa em 1")]
    [InlineData(1, 5, 5, "ck_periodos_de_trabalho_da_banca_termino")]
    [InlineData(1, 6, 5, "ck_periodos_de_trabalho_da_banca_termino")]
    [InlineData(0, 5, 6, "ck_periodos_de_trabalho_da_banca_chamada")]
    public async Task PeriodoInvalido_Recusado(int chamada, int horaInicial, int horaFinal, string restricao)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo);

        (await InserirPeriodoAsync(banca, chamada, horaInicial, horaFinal)).ConstraintName.Should().Be(restricao);
    }

    [Fact(DisplayName = "O cadastro não se apaga")]
    public async Task Cadastro_NaoSeApaga()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo);

        (await RecusaAsync(fixture, $"DELETE FROM selecao.cadastros_das_bancas WHERE id = {banca}")).ConstraintName.Should().Be("ck_cadastros_das_bancas_nao_apaga");
        (await RecusaAsync(fixture, $"TRUNCATE selecao.cadastros_das_bancas CASCADE")).SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
    }

    [Fact(DisplayName = "O encerramento gravado não muda nem se desfaz")]
    public async Task Encerramento_Definitivo()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo);
        await EncerrarAsync(fixture, processo, banca);

        PostgresException[] recusas =
        [
            await RecusaAsync(fixture, $"UPDATE selecao.cadastros_das_bancas SET encerrada_em = now() WHERE id = {banca}"),
            await RecusaAsync(fixture, $"UPDATE selecao.cadastros_das_bancas SET encerrada_por_conta_id = 'outra' WHERE id = {banca}"),
            await RecusaAsync(fixture,
                $"UPDATE selecao.cadastros_das_bancas SET encerrada_em = NULL, encerrada_por_emissor = NULL, encerrada_por_conta_id = NULL WHERE id = {banca}"),
        ];

        recusas.Should().OnlyContain(static recusa => recusa.ConstraintName == "ck_cadastros_das_bancas_encerramento_definitivo");
    }

    private async Task<PostgresException[]> RecusasDoHistoricoAsync() =>
    [
        await RecusaAsync(fixture, $"UPDATE selecao.alteracoes_da_banca SET valor_novo = 'outro'"),
        await RecusaAsync(fixture, $"DELETE FROM selecao.alteracoes_da_banca"),
        await RecusaAsync(fixture, $"TRUNCATE selecao.alteracoes_da_banca"),
    ];

    private async Task<PostgresException[]> RecusasDosParametrosAsync() =>
    [
        await RecusaAsync(fixture, $"UPDATE selecao.parametros_da_entrevista SET duracao_em_minutos = 99"),
        await RecusaAsync(fixture, $"DELETE FROM selecao.parametros_da_entrevista"),
        await RecusaAsync(fixture, $"TRUNCATE selecao.parametros_da_entrevista"),
    ];

    [Fact(DisplayName = "O registro das mudanças e o dos parâmetros da entrevista não mudam nem se apagam")]
    public async Task Registros_SomenteInclusao()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await CadastrarAsync(fixture, processo);
        await DefinirParametrosAsync(fixture, processo, 20);

        PostgresException[] recusas = [.. await RecusasDoHistoricoAsync(), .. await RecusasDosParametrosAsync()];

        recusas.Should().OnlyContain(static recusa => recusa.SqlState == PostgresErrorCodes.CheckViolation && recusa.MessageText.Contains("é protegida contra esta operação", StringComparison.Ordinal));
    }

    [Theory(DisplayName = "O banco recusa nome vazio, falta de nome sem encerramento e encerramento sem autor")]
    [InlineData("  ", false, false, "ck_cadastros_das_bancas_nome")]
    [InlineData(null, false, false, "ck_cadastros_das_bancas_sem_nome")]
    [InlineData("Banca A", true, false, "ck_cadastros_das_bancas_encerramento")]
    [InlineData("Banca A", false, true, "ck_cadastros_das_bancas_encerramento")]
    public async Task CadastroInvalido_Recusado(string? nome, bool comInstante, bool comAutor, string restricao)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        DateTimeOffset? encerrada = comInstante ? Instante : null;
        string? autor = comAutor ? "conta" : null;

        PostgresException recusa = await RecusaAsync(fixture, $"""
            INSERT INTO selecao.cadastros_das_bancas (id, processo_seletivo_id, nome, encerrada_em, encerrada_por_emissor, encerrada_por_conta_id, created_at)
            VALUES ({CenarioDeDesignacaoEmBanca.Banca(processo)}, {processo.Id}, {nome}, {encerrada}, {autor}, {autor}, now())
            """);

        recusa.ConstraintName.Should().Be(restricao);
    }

    [Fact(DisplayName = "O cadastro e os parâmetros da entrevista não aceitam banca de outro processo")]
    public async Task BancaDeOutroProcesso_Recusada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid deOutro = CenarioDeDesignacaoEmBanca.Banca(await CenarioDeDesignacaoEmBanca.SemearAsync(fixture));

        (await RecusaAsync(fixture, $"""
            INSERT INTO selecao.cadastros_das_bancas (id, processo_seletivo_id, nome, created_at) VALUES ({deOutro}, {processo.Id}, 'Banca A', now())
            """)).ConstraintName.Should().Be("fk_cadastros_das_bancas_banca");
        (await RecusaAsync(fixture, $"""
            INSERT INTO selecao.parametros_da_entrevista (id, processo_seletivo_id, banca_id, numero, duracao_em_minutos, definida_por_emissor, definida_por_conta_id, definida_em)
            VALUES ({Guid.CreateVersion7()}, {processo.Id}, {deOutro}, 1, 20, 'emissor', 'conta', now())
            """)).ConstraintName.Should().Be("fk_parametros_da_entrevista_banca");
    }

    private Task<PostgresException> InserirPeriodoAsync(Guid banca, int? chamada, int horaInicial, int horaFinal) => RecusaAsync(fixture, $"""
        INSERT INTO selecao.periodos_de_trabalho_da_banca (id, banca_id, numero_da_chamada, inicia_em, termina_em)
        VALUES ({Guid.CreateVersion7()}, {banca}, {chamada}, {Manha.AddHours(horaInicial)}, {Manha.AddHours(horaFinal)})
        """);
}
