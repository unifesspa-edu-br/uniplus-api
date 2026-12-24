namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoCadastroDasBancas;

public sealed class DesignacaoEmBancaEncerradaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string Restricao = "ck_designacao_banca_nao_encerrada";

    [Fact(DisplayName = "A banca cadastrada recebe designação, e a encerrada não recebe outra")]
    public async Task IncluirDesignacao_BancaEncerrada_Recusa()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo);
        await DesignarAsync(banca, "primeira");
        await EncerrarAsync(fixture, processo, banca);

        Func<Task> designar = () => DesignarAsync(banca, "segunda");

        (await designar.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be(Restricao);
    }

    [Fact(DisplayName = "A designação em montagem não se registra depois do encerramento da banca")]
    public async Task RegistrarDesignacao_BancaEncerrada_Recusa()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo);
        await DesignarAsync(banca, "primeira");
        await EncerrarAsync(fixture, processo, banca);

        PostgresException recusa = await RecusaAsync(fixture, $"UPDATE selecao.designacoes_na_banca SET designada_em = now() WHERE banca_id = {banca}");

        recusa.ConstraintName.Should().Be(Restricao);
    }

    private async Task DesignarAsync(Guid banca, string conta)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.Add(CenarioDeDesignacaoEmBanca.NovaDesignacao(banca, pessoa: new("emissor", conta)));
        await contexto.SaveChangesAsync();
    }
}
