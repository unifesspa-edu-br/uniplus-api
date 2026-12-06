namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class AusenciaDeModeloNoAcervoTests(ConfiguracaoDbFixture banco, MinioContainerFixture minio)
    : IClassFixture<MinioContainerFixture>, IAsyncLifetime
{
    private readonly AcervoDosModelosDeTeste _acervo = new(banco, minio);
    public Task InitializeAsync() => _acervo.ProvisionarAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ArquivoConfirmado_AntesDaAtivacao_NaoExisteNoAcervo()
    {
        await using UniPlusDbContext db = _acervo.Contexto();
        ModeloDeDocumento modelo = AcervoDosModelosDeTeste.Criar(db);
        ArquivoDoModeloDeDocumento arquivo = await _acervo.ConfirmarAsync(modelo, "PDF");
        await db.SaveChangesAsync();
        await _acervo.CopiarAsync(db, modelo.Id, arquivo.Id);
        (await _acervo.ObjetosAsync(modelo.Id)).Should().BeEmpty();
    }

}
