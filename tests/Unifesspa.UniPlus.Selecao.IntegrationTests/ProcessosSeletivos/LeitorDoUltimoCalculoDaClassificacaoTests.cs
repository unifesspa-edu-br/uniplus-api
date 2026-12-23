namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

[Trait("Category", "Integration")]
public sealed class LeitorDoUltimoCalculoDaClassificacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string Item = "resultado-preliminar";

    [Fact(DisplayName = "Entre os cálculos do item, lê o de maior número, mesmo gravado antes dos outros")]
    public async Task Ler_VariosCalculos_DevolveODeMaiorNumero()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        CalculoDaClassificacao maisRecente = await GravarAsync(cenario, 10);
        await GravarAsync(cenario, 2);

        UltimoCalculoDaClassificacao? lido = await LerAsync(cenario.ProcessoId, Item, 1);

        lido.Should().Be(new UltimoCalculoDaClassificacao(maisRecente.Id, 10, cenario.VersaoId, maisRecente.Situacao,
            maisRecente.ResumoDasEntradas, maisRecente.ResumoDoResultado, maisRecente.CalculadoEm, maisRecente.VersaoDoCalculo));
    }

    [Fact(DisplayName = "O cálculo de outro processo, de outro item ou de outro ciclo não é lido")]
    public async Task Ler_OutraOcorrencia_DevolveNulo()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        CenarioDoCalculoDaClassificacao semCalculo = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await GravarAsync(cenario, 1);

        (await LerAsync(semCalculo.ProcessoId, Item, 1)).Should().BeNull();
        (await LerAsync(cenario.ProcessoId, "resultado-definitivo", 1)).Should().BeNull();
        (await LerAsync(cenario.ProcessoId, Item, 2)).Should().BeNull();
    }

    private async Task<CalculoDaClassificacao> GravarAsync(CenarioDoCalculoDaClassificacao cenario, int numero)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] inscricoes = await cenario.InscreverAsync(contexto, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);
        CalculoDaClassificacao calculo = cenario.Registrar(ResultadosDaClassificacaoDeTeste.Concluida(inscricoes), numero);
        new CalculosDaClassificacaoRepository(contexto).Adicionar(calculo);
        await contexto.SaveChangesAsync();
        return calculo;
    }

    private async Task<UltimoCalculoDaClassificacao?> LerAsync(Guid processoId, string item, int ciclo)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await new LeitorDoUltimoCalculoDaClassificacao(contexto).LerAsync(OcorrenciaDoItemDoEdital.Criar(processoId, item, ciclo));
    }
}
