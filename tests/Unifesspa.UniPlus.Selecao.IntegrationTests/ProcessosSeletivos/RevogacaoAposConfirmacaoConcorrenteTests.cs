namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class RevogacaoAposConfirmacaoConcorrenteTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Revogar_ConfirmacaoRetemTrava_UsaInstantePosteriorAEspera()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        DesignacaoNaBanca linha = await c.IncluirEmMontagemAsync(banca, new PessoaDaBanca("emissor", "nova"), FuncaoNaBanca.Presidencia);
        DateTimeOffset instante = CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1);
        await using TransacaoQueRetemBloqueios confirmacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ConfirmarAsync(confirmacao, c, banca, instante)).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios revogacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        FakeTimeProvider relogio = new(instante.AddDays(-1));
        Task<Result> espera = RevogarAsync(revogacao, c, banca, linha.Id, relogio);
        await AguardarBloqueioAsync(fixture.ConnectionString, revogacao.Contexto);
        relogio.SetUtcNow(instante.AddDays(1));
        await confirmacao.ConfirmarAsync();
        (await espera.WaitAsync(EsperaMaxima)).IsSuccess.Should().BeTrue();
        await ConferirRevogacaoAsync(revogacao, c, banca, instante);
    }

    private static async Task ConferirRevogacaoAsync(TransacaoQueRetemBloqueios revogacao, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, DateTimeOffset instante)
    {
        await revogacao.ConfirmarAsync();
        (await c.DesignacoesDaBancaAsync(banca.BancaId)).Single().RevogadaEm.Should().Be(instante.AddDays(1));
    }
}
