namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeVersaoVigentePersistida;

[Collection(VersaoVigentePersistenciaColecao.Nome)]
public sealed class VersoesPorIdentificadorPersistenciaTests(ProcessoSeletivoDbFixture fixture)
{
    [Fact]
    public async Task ObterVersoesPorIds_ComVersoesExistentesEDesconhecida_RetornaSomentePedidas()
    {
        CenarioDeVersaoVigentePersistida cenario = new(fixture);
        (_, VersaoConfiguracao anterior, VersaoConfiguracao atual) = await cenario.PublicarERetificarAsync(
            nameof(ObterVersoesPorIds_ComVersoesExistentesEDesconhecida_RetornaSomentePedidas), new RelogioManualDaVigencia(T0), TimeSpan.FromDays(1));
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        ProcessoSeletivoRepository repositorio = ProcessoSeletivoRepositoryDeTeste.Criar(contexto);
        IReadOnlyList<VersaoConfiguracao> resultado = await repositorio.ObterVersoesPorIdsAsync([anterior.Id, Guid.NewGuid()], CancellationToken.None);
        resultado.Select(static v => v.Id).Should().BeEquivalentTo([anterior.Id]);
        resultado.Should().NotContain(v => v.Id == atual.Id);
    }
}
