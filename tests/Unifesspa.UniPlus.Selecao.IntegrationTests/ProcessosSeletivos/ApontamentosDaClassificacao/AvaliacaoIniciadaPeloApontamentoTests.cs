namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApontamentosDaClassificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

[Trait("Category", "Integration")]
public sealed class AvaliacaoIniciadaPeloApontamentoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 15, 14, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "O apontamento feito depois do início da etapa conta como avaliação iniciada, sem parecer algum")]
    public async Task ListarAvaliacoesIniciadas_ApontamentoDepoisDoInicio_Conta()
    {
        await using CenarioDoParecerSobreOCalculo c = await CenarioDoParecerSobreOCalculo.CriarAsync(fixture.CreateDbContext, Inicio);
        Guid[] pessoas = await c.InscreverAsync(6);
        CalculoDaClassificacao calculo = await c.CalcularAsync(pessoas);
        await c.ApontarAsync(calculo, null, Inicio.AddHours(1));
        FonteDaAvaliacaoDaClassificacao fonte = new(c.Contexto);

        (await fonte.ListarAsync(c.ProcessoId)).Should()
            .Equal(new AvaliacaoIniciadaNoLugar(LugarDaDecisao.DaEtapa(c.EtapaId), Inicio.AddHours(1)));
        (await fonte.ListarAsync(Guid.NewGuid())).Should().BeEmpty();
    }

    [Fact(DisplayName = "O apontamento feito antes do início da etapa não conta")]
    public async Task ListarAvaliacoesIniciadas_ApontamentoAntesDoInicio_NaoConta()
    {
        await using CenarioDoParecerSobreOCalculo c = await CenarioDoParecerSobreOCalculo.CriarAsync(fixture.CreateDbContext, Inicio);
        Guid[] pessoas = await c.InscreverAsync(6);
        await c.ApontarAsync(await c.CalcularAsync(pessoas), null, Inicio.AddDays(-5));
        FonteDaAvaliacaoDaClassificacao fonte = new(c.Contexto);

        (await fonte.ListarAsync(c.ProcessoId)).Should().BeEmpty();
    }
}
