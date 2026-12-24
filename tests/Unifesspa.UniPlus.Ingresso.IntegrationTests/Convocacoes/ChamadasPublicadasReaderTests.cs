namespace Unifesspa.UniPlus.Ingresso.IntegrationTests.Convocacoes;

using AwesomeAssertions;

using Infrastructure;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(IngressoComPostgres.Name)]
public sealed class ChamadasPublicadasReaderTests(MonolitoPostgresFixture fixture)
{
    [Fact(DisplayName = "A chamada excluída continua entre as publicadas do processo, marcada como excluída")]
    public async Task DoProcesso_ComChamadaExcluida_VemMarcada()
    {
        Chamada excluida = new ChamadaDeTeste().Construir();
        Chamada mantida = new ChamadaDeTeste { ProcessoSeletivoId = excluida.ProcessoSeletivoId, Numero = 2 }.Construir();
        excluida.MarkAsDeleted("teste", ChamadaDeTeste.Publicacao);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.AddRange(excluida, mantida);
        await contexto.SaveChangesAsync();

        IReadOnlyList<ChamadaPublicadaView> lidas = await escopo.ServiceProvider.GetRequiredService<IChamadasPublicadasReader>()
            .DoProcessoAsync(excluida.ProcessoSeletivoId, CancellationToken.None);

        lidas.Select(static lida => (lida.ChamadaId, lida.Excluida)).Should().BeEquivalentTo([(excluida.Id, true), (mantida.Id, false)]);
    }
}
