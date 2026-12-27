namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

/// <summary>
/// Os casos de condução que envolvem a substituição da vice-presidência e o lugar da banca na versão publicada. No cenário, a
/// substituição vai do dia 2 ao dia 4.
/// </summary>
public sealed class ConducaoDosTrabalhosDaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly PessoaDaBanca Suplente = new("emissor", "suplente");
    private static readonly DateTimeOffset DuranteASubstituicao = Inicio.AddDays(3);

    [Fact(DisplayName = "o suplente que substitui o vice conduz, mas não exerce a presidência que os atos do INEP exigem")]
    public async Task SuplenteSubstituindoOVice_NaoExerceAPresidencia()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(cenario.VicePresidencia, await DesignarSuplenteAsync(cenario));
        (await ConduzAsync(cenario, Suplente, DuranteASubstituicao)).Should().BeTrue();
        (await cenario.Consulta.ExercePresidenciaAsync(
            Suplente.Emissor, Suplente.ContaId, cenario.ProcessoId, cenario.Banca, DuranteASubstituicao, default)).Should().BeFalse();
    }

    [Fact(DisplayName = "enquanto o vice substitui a presidência, conduzem ele e o suplente registrado para substituí-lo")]
    public async Task ViceSubstituidoQueSubstituiAPresidencia_OSuplenteTambemConduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(cenario.VicePresidencia, await DesignarSuplenteAsync(cenario));
        await cenario.SubstituirAsync(Inicio);
        (await ConduzAsync(cenario, Vice, DuranteASubstituicao)).Should().BeTrue();
        (await ConduzAsync(cenario, Suplente, DuranteASubstituicao)).Should().BeTrue();
    }

    [Fact(DisplayName = "quem conduz uma banca não conduz a que está em outro lugar da versão publicada")]
    public async Task BancaForaDoLugarNaVersao_NaoConduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        VinculosDaBanca lugar = VinculosDaBanca.From(
            Guid.CreateVersion7(), cenario.Banca.BancaId, versaoConfiguracaoId: cenario.VersaoId).Value!;
        (await cenario.Consulta.ConduzOTrabalhoDaBancaAsync(
            Vice.Emissor, Vice.ContaId, cenario.ProcessoId, lugar, DuranteASubstituicao, default)).Should().BeFalse();
    }

    private static Task<DesignacaoNaBanca> DesignarSuplenteAsync(CenarioDeDesignacaoParaAutorizacao cenario) =>
        cenario.DesignarAsync(cenario.Banca, Suplente, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);

    private static Task<bool> ConduzAsync(CenarioDeDesignacaoParaAutorizacao cenario, PessoaDaBanca pessoa, DateTimeOffset instante) =>
        cenario.Consulta.ConduzOTrabalhoDaBancaAsync(pessoa.Emissor, pessoa.ContaId, cenario.ProcessoId, cenario.Banca, instante, default);
}
