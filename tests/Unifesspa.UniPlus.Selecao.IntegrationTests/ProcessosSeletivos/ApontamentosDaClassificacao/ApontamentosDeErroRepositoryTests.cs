namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApontamentosDaClassificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

[Trait("Category", "Integration")]
public sealed class ApontamentosDeErroRepositoryTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly DateTimeOffset Instante = new(2026, 1, 10, 14, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Conta só os apontamentos do cálculo e lista só os do mesmo alvo")]
    public async Task ContarEListar_DoisCalculos_SoOsDoCalculoEDoAlvo()
    {
        await using CenarioDoParecerSobreOCalculo c = await CenarioDoParecerSobreOCalculo.CriarAsync(fixture.CreateDbContext);
        Guid[] pessoas = await c.InscreverAsync(6);
        CalculoDaClassificacao primeiro = await c.CalcularAsync(pessoas);
        PessoaNoCurso pessoa = ApontamentoGravadoNoCenario.NoCurso(primeiro, pessoas[0]);
        ErroApontadoNoCalculo doCalculo = await c.ApontarAsync(primeiro, null, Instante);
        ErroApontadoNoCalculo daPessoa = await c.ApontarAsync(primeiro, pessoa, Instante.AddHours(1));
        CalculoDaClassificacao segundo = await c.CalcularAsync(pessoas);
        ApontamentosDeErroRepository repositorio = new(c.Contexto);

        (await repositorio.ContarSemEncerramentoAsync(primeiro.Id, default)).Should().Be(2);
        (await repositorio.ContarSemEncerramentoAsync(segundo.Id, default)).Should().Be(0);
        (await repositorio.ListarSemEncerramentoAsync(primeiro.Id, null, default)).Select(static a => a.Id).Should().Equal(doCalculo.Id);
        (await repositorio.ListarSemEncerramentoAsync(primeiro.Id, pessoa, default)).Select(static a => a.Id).Should().Equal(daPessoa.Id);
        (await repositorio.ListarSemEncerramentoAsync(segundo.Id, null, default)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca que só apontou erro aparece entre as que já praticaram atos, só no processo dela")]
    public async Task LerAtosDasBancas_BancaComApontamento_Conta()
    {
        await using CenarioDoParecerSobreOCalculo c = await CenarioDoParecerSobreOCalculo.CriarAsync(fixture.CreateDbContext);
        Guid[] pessoas = await c.InscreverAsync(6);
        await c.ApontarAsync(await c.CalcularAsync(pessoas), null, Instante);
        AtosPraticadosPelasBancas atos = new(c.Contexto);

        AtosDasBancas lidos = await atos.LerAsync(c.ProcessoId, [c.BancaId, Guid.NewGuid()], default);

        lidos.ComApontamentoDeErro.Should().Equal(c.BancaId);
        lidos.ComParecerDaClassificacao.Should().BeEmpty();
        (await atos.LerAsync(Guid.NewGuid(), [c.BancaId], default)).ComApontamentoDeErro.Should().BeEmpty();
    }
}
