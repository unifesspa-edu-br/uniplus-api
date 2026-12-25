namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

/// <summary>Quem integra a banca, em exercício ou não, ao lado de quem está em exercício nela.</summary>
[Trait("Category", "Integration")]
public sealed class IntegranteDaBancaPorDesignacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly PessoaDaBanca Suplente = new("emissor", "suplente");

    [Fact(DisplayName = "O suplente que não substitui ninguém integra a banca e não está em exercício")]
    public async Task IntegraABanca_SuplenteSemSubstituicao_Verdadeiro()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.DesignarAsync(cenario.Banca, Suplente, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);

        (await IntegraAsync(cenario, Suplente, Inicio.AddDays(3))).Should().BeTrue();
        (await cenario.TemDesignacaoAsync(Suplente, Inicio.AddDays(3))).Should().BeFalse();
    }

    [Fact(DisplayName = "O titular substituído continua integrando a banca durante a substituição, sem estar em exercício")]
    public async Task IntegraABanca_TitularSubstituido_Verdadeiro()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);

        (await IntegraAsync(cenario, Presidente, Inicio.AddDays(3))).Should().BeTrue();
        (await cenario.TemDesignacaoAsync(Presidente, Inicio.AddDays(3))).Should().BeFalse();
    }

    [Theory(DisplayName = "Só integra a banca dentro da vigência: do início, inclusive, ao fim, exclusive")]
    [InlineData(-10, false)]
    [InlineData(0, true)]
    [InlineData(8_639_999_999_990, true)]
    [InlineData(8_640_000_000_000, false)]
    public async Task IntegraABanca_NosLimitesDaVigencia(long ticksDepoisDoInicio, bool integra)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);

        (await IntegraAsync(cenario, Presidente, Inicio.AddTicks(ticksDepoisDoInicio))).Should().Be(integra);
    }

    [Fact(DisplayName = "A designação revogada deixa de integrar a banca no instante da revogação")]
    public async Task IntegraABanca_Revogada_Falso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        cenario.Presidencia.Revogar(Presidente, Inicio.AddDays(1));
        await cenario.Contexto.SaveChangesAsync();

        (await IntegraAsync(cenario, Presidente, Inicio.AddDays(1))).Should().BeFalse();
    }

    [Fact(DisplayName = "Integrar uma banca não vale para outra do mesmo processo nem para a mesma em outra fase")]
    public async Task IntegraABanca_OutraBancaOuOutroLugar_Falso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        VinculosDaBanca outroLugar = VinculosDaBanca.From(Guid.CreateVersion7(), cenario.Banca.BancaId).Value!;

        (await IntegraAsync(cenario, Presidente, Inicio, await cenario.BancaDaEtapaAsync())).Should().BeFalse();
        (await IntegraAsync(cenario, Presidente, Inicio, outroLugar)).Should().BeFalse();
    }

    private static Task<bool> IntegraAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, PessoaDaBanca pessoa, DateTimeOffset instante, VinculosDaBanca? banca = null) =>
        cenario.Consulta.IntegraABancaAsync(
            pessoa.Emissor, pessoa.ContaId, cenario.ProcessoId, banca ?? cenario.Banca, instante, CancellationToken.None);
}
