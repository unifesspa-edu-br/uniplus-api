namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

internal static class ApoioDasTabelasDoConflito
{
    internal static async Task<(Escopo, Guid, LinhaDoConflitoDoRetorno)> CriarLinhaAsync(InscricaoDbFixture fixture)
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        LoteDeNotasDoEnem lote = NovoLote(escopo, new([], [], [new(inscricao, LinhasEmConflito(2, 3))]), Hash, DateTimeOffset.UtcNow);
        await SalvarAsync(fixture, lote);
        return (escopo, inscricao, lote.Ocorrencias.Single().LinhasDoConflito.First());
    }
}
