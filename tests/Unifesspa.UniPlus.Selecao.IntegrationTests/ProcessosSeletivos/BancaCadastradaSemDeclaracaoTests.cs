namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoCadastroDasBancas;

/// <summary>A banca que a unidade cadastra não tem declaração, e o banco só a aceita ao lado de uma banca do edital.</summary>
public sealed class BancaCadastradaSemDeclaracaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "A nova subida aceita a banca cadastrada e a mantém")]
    public async Task NovaSubida_ComBancaCadastrada_Termina()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo, Periodo(1, 0, 4));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        await contexto.PrepararOBancoAsync();

        (await contexto.Set<IdentidadeDaBanca>().AsNoTracking().SingleAsync(identidade => identidade.Id == banca))
            .BancaDeOrigemId.Should().Be(CenarioDeDesignacaoEmBanca.Banca(processo));
    }

    [Fact(DisplayName = "Mudar as bancas declaradas não retira a cadastrada")]
    public async Task MudarDeclaradas_MantemACadastrada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo);
        await using (UniPlusDbContext contexto = fixture.CreateDbContext())
        {
            CenarioIdentidadeDasBancas.SubstituirBancasDaEtapa(
                await CenarioIdentidadeDasBancas.CarregarAsync(contexto, processo.Id), CenarioIdentidadeDasBancas.Banca("banca_nova"));
            await contexto.SaveChangesAsync();
        }

        await using UniPlusDbContext depois = fixture.CreateDbContext();
        IdentidadeDaBanca[] bancas = await depois.Set<IdentidadeDaBanca>().AsNoTracking().Where(identidade => identidade.ProcessoSeletivoId == processo.Id).ToArrayAsync();
        bancas.Should().HaveCount(3).And.ContainSingle(identidade => identidade.Id == banca && identidade.RetiradaNaVersao == null);
        bancas.Should().ContainSingle(static identidade => identidade.Chave.Valor == "banca_nova");
    }

    private async Task RetirarNaMesmaTransacaoAsync(Guid origem, Guid banca)
    {
        await using TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await CenarioDeDesignacaoEmBanca.RetirarBancaAsync(retirada.Contexto, origem);
        await CenarioDeDesignacaoEmBanca.RetirarBancaAsync(retirada.Contexto, banca);
        await retirada.ConfirmarAsync();
    }

    [Fact(DisplayName = "A banca do edital sai junto com a cadastrada ao lado dela, e a subida seguinte termina")]
    public async Task RetirarOrigemECadastrada_Aceita()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid origem = CenarioDeDesignacaoEmBanca.Banca(processo);
        Guid banca = await CadastrarAsync(fixture, processo);
        await RetirarNaMesmaTransacaoAsync(origem, banca);

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await contexto.PrepararOBancoAsync();

        (await contexto.Set<IdentidadeDaBanca>().CountAsync(identidade =>
            (identidade.Id == origem || identidade.Id == banca) && identidade.RetiradaNaVersao == 1)).Should().Be(2);
    }

    [Fact(DisplayName = "A origem não pode ser outra banca cadastrada")]
    public async Task OrigemCadastrada_Recusada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid cadastrada = await CadastrarAsync(fixture, processo);

        PostgresException recusa = await InserirAsync(processo.Id, "FASE", cadastrada);

        recusa.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        recusa.MessageText.Should().Contain("cadastrada pela unidade");
    }

    [Fact(DisplayName = "A banca do edital, que tem declaração, não passa a ser cadastrada")]
    public async Task DeclaradaComOrigem_Recusada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid cadastrada = await CadastrarAsync(fixture, processo);

        PostgresException recusa = await RecusaAsync(fixture,
            $"UPDATE selecao.bancas SET banca_de_origem_id = {cadastrada} WHERE id = {CenarioDeDesignacaoEmBanca.Banca(processo)}");

        recusa.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        recusa.MessageText.Should().Contain("cadastrada pela unidade");
    }

    [Fact(DisplayName = "A banca sem origem continua a exigir a declaração")]
    public async Task SemOrigemNemDeclaracao_Recusada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);

        PostgresException recusa = await InserirAsync(processo.Id, "FASE", origem: null);

        recusa.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        recusa.MessageText.Should().Contain("exatamente uma declaração");
    }

    [Fact(DisplayName = "A origem fica no mesmo processo e no mesmo lugar")]
    public async Task OrigemEmOutroProcessoOuLugar_Recusada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        ProcessoSeletivo outro = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid origem = CenarioDeDesignacaoEmBanca.Banca(processo);

        PostgresException[] recusas = [await InserirAsync(outro.Id, "FASE", origem), await InserirAsync(processo.Id, "ETAPA", origem)];

        recusas.Should().OnlyContain(static recusa => recusa.ConstraintName == "fk_bancas_banca_de_origem");
    }

    private Task<PostgresException> InserirAsync(Guid processo, string lugar, Guid? origem) => RecusaAsync(fixture, $"""
        INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, banca_de_origem_id)
        VALUES ({Guid.CreateVersion7()}, {processo}, 'inserida', {lugar}, {origem})
        """);
}
