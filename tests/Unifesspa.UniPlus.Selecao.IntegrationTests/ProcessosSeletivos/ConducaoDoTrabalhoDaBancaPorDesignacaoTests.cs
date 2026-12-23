namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

/// <summary>Quem conduz a banca: a presidência, a vice-presidência e quem substitui uma delas. No cenário, a substituição vai do dia 2 ao dia 4.</summary>
public sealed class ConducaoDoTrabalhoDaBancaPorDesignacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly PessoaDaBanca Suplente = new("emissor", "suplente");
    private static readonly PessoaDaBanca Integrante = new("emissor", "integrante");

    [Fact]
    public async Task ConduzOTrabalho_SemSubstituicao_PresidenciaEViceConduzemEIntegranteNao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.DesignarAsync(cenario.Banca, Integrante, FuncaoNaBanca.Integrante);

        (await ConduzAsync(cenario, Presidente, 1)).Should().BeTrue();
        (await ConduzAsync(cenario, Vice, 1)).Should().BeTrue();
        (await ConduzAsync(cenario, Integrante, 1)).Should().BeFalse();
    }

    [Fact]
    public async Task ConduzOTrabalho_ViceSubstituindoAPresidencia_PresidenciaSubstituidaNaoConduzEVoltaNoFim()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);

        (await ConduzAsync(cenario, Vice, 3)).Should().BeTrue();
        (await ConduzAsync(cenario, Presidente, 3)).Should().BeFalse();
        (await ConduzAsync(cenario, Presidente, 4)).Should().BeTrue();
    }

    [Fact]
    public async Task ConduzOTrabalho_SuplenteSubstituindoAVice_ConduzSoDuranteASubstituicaoNoLugarDela()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(cenario.Banca, Suplente, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirAsync(cenario.VicePresidencia, suplente);

        (await ConduzAsync(cenario, Suplente, 1)).Should().BeFalse();
        (await ConduzAsync(cenario, Suplente, 3)).Should().BeTrue();
        (await ConduzAsync(cenario, Vice, 3)).Should().BeFalse();
        (await ConduzAsync(cenario, Suplente, 4)).Should().BeFalse();
    }

    [Fact]
    public async Task ConduzOTrabalho_SuplenteSubstituindoIntegrante_NaoConduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        DesignacaoNaBanca integrante = await cenario.DesignarAsync(cenario.Banca, Integrante, FuncaoNaBanca.Integrante);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(cenario.Banca, Suplente, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirAsync(integrante, suplente);

        (await ConduzAsync(cenario, Suplente, 3)).Should().BeFalse();
    }

    [Fact]
    public async Task ConduzOTrabalho_DesignacaoRevogadaOuDeOutraBanca_NaoConduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        (await ConduzAsync(cenario, Presidente, 1, await cenario.BancaDaEtapaAsync())).Should().BeFalse();

        cenario.Presidencia.Revogar(Presidente, Inicio.AddDays(1));
        await cenario.Contexto.SaveChangesAsync();

        (await ConduzAsync(cenario, Presidente, 1)).Should().BeFalse();
    }

    private static Task<bool> ConduzAsync(CenarioDeDesignacaoParaAutorizacao cenario, PessoaDaBanca pessoa, int dia, VinculosDaBanca? banca = null) =>
        cenario.Consulta.ConduzOTrabalhoDaBancaAsync(
            pessoa.Emissor, pessoa.ContaId, cenario.ProcessoId, banca ?? cenario.Banca, Inicio.AddDays(dia), CancellationToken.None);
}
