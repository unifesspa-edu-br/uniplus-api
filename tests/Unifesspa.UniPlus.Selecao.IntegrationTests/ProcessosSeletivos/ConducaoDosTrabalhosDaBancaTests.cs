namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

/// <summary>
/// Quem conduz os trabalhos da banca, pelas designações e substituições gravadas no banco. A substituição de cada cenário vale do
/// segundo ao quarto dia da vigência.
/// </summary>
public sealed class ConducaoDosTrabalhosDaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly PessoaDaBanca Suplente = new("emissor", "suplente");
    private static readonly PessoaDaBanca Integrante = new("emissor", "integrante");
    private static readonly DateTimeOffset DuranteASubstituicao = Inicio.AddDays(3);

    [Fact(DisplayName = "a presidência não substituída conduz")]
    public async Task PresidenciaSemSubstituicao_Conduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        (await ConduzAsync(cenario, Presidente, DuranteASubstituicao)).Should().BeTrue();
    }

    [Fact(DisplayName = "o vice conduz sem substituição registrada, embora não exerça a presidência")]
    public async Task ViceSemSubstituicao_ConduzSemExercerAPresidencia()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        (await ConduzAsync(cenario, Vice, DuranteASubstituicao)).Should().BeTrue();
        (await cenario.Consulta.ExercePresidenciaAsync(
            Vice.Emissor, Vice.ContaId, cenario.ProcessoId, cenario.Banca, DuranteASubstituicao, default)).Should().BeFalse();
    }

    [Fact(DisplayName = "a presidência substituída não conduz e volta a conduzir no instante em que a substituição termina")]
    public async Task PresidenciaSubstituida_NaoConduzAteOFimDaSubstituicao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        DateTimeOffset fim = Inicio.AddDays(4);
        (await ConduzAsync(cenario, Presidente, fim.AddTicks(-10))).Should().BeFalse();
        (await ConduzAsync(cenario, Presidente, fim)).Should().BeTrue();
    }

    [Fact(DisplayName = "o vice que substitui a presidência conduz")]
    public async Task ViceSubstituindoAPresidencia_Conduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        (await ConduzAsync(cenario, Vice, DuranteASubstituicao)).Should().BeTrue();
    }

    [Fact(DisplayName = "o suplente que substitui o vice conduz, e o vice substituído não, até a substituição terminar")]
    public async Task SuplenteSubstituindoOVice_Conduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(cenario.VicePresidencia, await DesignarSuplenteAsync(cenario));
        (await ConduzAsync(cenario, Vice, DuranteASubstituicao)).Should().BeFalse();
        (await ConduzAsync(cenario, Suplente, DuranteASubstituicao)).Should().BeTrue();
        (await ConduzAsync(cenario, Vice, Inicio.AddDays(4))).Should().BeTrue();
        (await ConduzAsync(cenario, Suplente, Inicio.AddDays(4))).Should().BeFalse();
    }

    [Fact(DisplayName = "o suplente que substitui o vice conduz, mas não exerce a presidência que os atos do INEP exigem")]
    public async Task SuplenteSubstituindoOVice_NaoExerceAPresidencia()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(cenario.VicePresidencia, await DesignarSuplenteAsync(cenario));
        (await cenario.Consulta.ExercePresidenciaAsync(
            Suplente.Emissor, Suplente.ContaId, cenario.ProcessoId, cenario.Banca, DuranteASubstituicao, default)).Should().BeFalse();
    }

    [Fact(DisplayName = "enquanto o vice substitui a presidência, conduz o vice, e não o suplente registrado para substituí-lo")]
    public async Task ViceSubstituidoQueSubstituiAPresidencia_ConduzNoLugarDoSuplente()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(cenario.VicePresidencia, await DesignarSuplenteAsync(cenario));
        await cenario.SubstituirAsync(Inicio);
        (await ConduzAsync(cenario, Vice, DuranteASubstituicao)).Should().BeTrue();
        (await ConduzAsync(cenario, Suplente, DuranteASubstituicao)).Should().BeFalse();
    }

    [Fact(DisplayName = "o integrante sem função de presidência ou vice não conduz")]
    public async Task Integrante_NaoConduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.DesignarAsync(cenario.Banca, Integrante, FuncaoNaBanca.Integrante);
        (await ConduzAsync(cenario, Integrante, DuranteASubstituicao)).Should().BeFalse();
    }

    [Fact(DisplayName = "o suplente que substitui um integrante não conduz")]
    public async Task SuplenteSubstituindoIntegrante_NaoConduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        DesignacaoNaBanca integrante = await cenario.DesignarAsync(cenario.Banca, Integrante, FuncaoNaBanca.Integrante);
        await cenario.SubstituirAsync(integrante, await DesignarSuplenteAsync(cenario));
        (await ConduzAsync(cenario, Suplente, DuranteASubstituicao)).Should().BeFalse();
    }

    [Fact(DisplayName = "o vice com a designação revogada não conduz")]
    public async Task ViceRevogado_NaoConduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        cenario.VicePresidencia.Revogar(Presidente, Inicio.AddDays(1));
        await cenario.Contexto.SaveChangesAsync();
        (await ConduzAsync(cenario, Vice, Inicio.AddDays(1))).Should().BeFalse();
    }

    [Fact(DisplayName = "quem conduz uma banca não conduz a que está em outro lugar da versão publicada")]
    public async Task BancaForaDoLugarNaVersao_NaoConduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        VinculosDaBanca lugar = VinculosDaBanca.From(
            Guid.CreateVersion7(), cenario.Banca.BancaId, versaoConfiguracaoId: cenario.VersaoId).Value!;
        (await cenario.Consulta.ConduzOsTrabalhosAsync(
            Vice.Emissor, Vice.ContaId, cenario.ProcessoId, lugar, DuranteASubstituicao, default)).Should().BeFalse();
    }

    private static Task<DesignacaoNaBanca> DesignarSuplenteAsync(CenarioDeDesignacaoParaAutorizacao cenario) =>
        cenario.DesignarAsync(cenario.Banca, Suplente, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);

    private static Task<bool> ConduzAsync(CenarioDeDesignacaoParaAutorizacao cenario, PessoaDaBanca pessoa, DateTimeOffset instante) =>
        cenario.Consulta.ConduzOsTrabalhosAsync(pessoa.Emissor, pessoa.ContaId, cenario.ProcessoId, cenario.Banca, instante, default);
}
