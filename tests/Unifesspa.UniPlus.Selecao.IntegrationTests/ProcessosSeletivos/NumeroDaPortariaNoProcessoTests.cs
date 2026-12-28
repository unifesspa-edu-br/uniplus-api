namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>O número da portaria não se repete no processo, e outro processo pode usar o mesmo (UNI-REQ-0276).</summary>
public sealed class NumeroDaPortariaNoProcessoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Cadastrar_NumeroRepetidoNoProcesso_OBancoRecusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await PortariasNoBancoDeTeste.CadastrarAsync(c.Contexto, c.ProcessoId, "PORTARIA 5/2026", c.Banca.BancaId);
        await using UniPlusDbContext outroContexto = fixture.CreateDbContext();

        Func<Task> repetir = () => PortariasNoBancoDeTeste.CadastrarAsync(outroContexto, c.ProcessoId, "portaria  5/2026", c.Banca.BancaId);

        DbUpdateException recusa = (await repetir.Should().ThrowAsync<DbUpdateException>()).Which;
        recusa.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be("ux_portarias_de_designacao_processo_numero");
    }

    [Fact]
    public async Task Cadastrar_MesmoNumeroEmOutroProcesso_GravaPortariaPropria()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);

        Guid noPrimeiro = (await PortariasNoBancoDeTeste.CadastrarAsync(c.Contexto, c.ProcessoId, "PORTARIA 7/2026", c.Banca.BancaId)).Id;
        Guid noOutro = (await PortariasNoBancoDeTeste.CadastrarAsync(outro.Contexto, outro.ProcessoId, "PORTARIA 7/2026", outro.Banca.BancaId)).Id;

        noOutro.Should().NotBe(noPrimeiro);
    }
}
