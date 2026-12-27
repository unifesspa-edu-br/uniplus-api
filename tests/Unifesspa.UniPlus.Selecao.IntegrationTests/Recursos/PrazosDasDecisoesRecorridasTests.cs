namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>Cada decisão recorrida responde com o fim e a versão do prazo em que foi contestada.</summary>
[Trait("Category", "Integration")]
public sealed class PrazosDasDecisoesRecorridasTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "As decisões do mesmo recurso têm o prazo dele, e a de outro recurso, o prazo do outro")]
    public async Task VariasDecisoes_CadaUmaComOPrazoDela()
    {
        (RecursoApresentado comDuas, PrazoDaDecisaoRecorrida prazoDasDuas) = await GravarAsync(CenarioDoRecursoGravado.Classificacao, CenarioDoRecursoGravado.Homologacao);
        (RecursoApresentado comUma, PrazoDaDecisaoRecorrida prazoDaOutra) = await GravarAsync(CenarioDoRecursoGravado.Classificacao);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazos = await new PrazoDeRecursoRepository(contexto)
            .ObterPrazosDasDecisoesAsync([comDuas.Decisoes[0].Id, comUma.Decisoes[0].Id, comDuas.Decisoes[1].Id, comUma.Decisoes[0].Id]);

        prazoDasDuas.Should().NotBe(prazoDaOutra);
        prazos.Should().BeEquivalentTo(new Dictionary<Guid, PrazoDaDecisaoRecorrida>
        {
            [comDuas.Decisoes[0].Id] = prazoDasDuas,
            [comDuas.Decisoes[1].Id] = prazoDasDuas,
            [comUma.Decisoes[0].Id] = prazoDaOutra,
        });
    }

    [Fact(DisplayName = "A decisão recorrida que não existe é erro, mesmo entre outras que existem, e a mensagem diz qual é")]
    public async Task DecisaoInexistente_Lanca()
    {
        (RecursoApresentado recurso, _) = await GravarAsync(CenarioDoRecursoGravado.Classificacao);
        Guid inexistente = Guid.CreateVersion7();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        Func<Task> obter = () => new PrazoDeRecursoRepository(contexto).ObterPrazosDasDecisoesAsync([recurso.Decisoes[0].Id, inexistente]);

        (await obter.Should().ThrowAsync<InvalidOperationException>()).Which.Message
            .Should().Contain(inexistente.ToString()).And.NotContain(recurso.Decisoes[0].Id.ToString());
    }

    private async Task<(RecursoApresentado Recurso, PrazoDaDecisaoRecorrida Prazo)> GravarAsync(params DecisaoContestada[] decisoes)
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        RecursoApresentado recurso = await cenario.GravarAsync(CenarioDoRecursoGravado.Envio(CenarioDoRecursoGravado.Texto, decisoes));
        return (recurso, new(cenario.Prazo.InicioDaAdmissao, cenario.Prazo.FimExclusivo, cenario.Prazo.VersaoConfiguracaoId));
    }
}
