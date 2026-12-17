namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

public sealed class DesignacaoEmBancaRetiradaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task InserirDesignacao_BancaRetirada_RecusaComRestricaoNomeada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await CenarioDeDesignacaoEmBanca.RetirarBancaAsync(transacao.Contexto, banca);
        transacao.Contexto.Add(CenarioDeDesignacaoEmBanca.NovaDesignacao(banca));
        Func<Task> gravar = () => transacao.Contexto.SaveChangesAsync();
        PostgresException falha = (await gravar.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<PostgresException>().Subject;
        falha.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        falha.ConstraintName.Should().Be("ck_designacao_banca_nao_retirada");
    }


}
