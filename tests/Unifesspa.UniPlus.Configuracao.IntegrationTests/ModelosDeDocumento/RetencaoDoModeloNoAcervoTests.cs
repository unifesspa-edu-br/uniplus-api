namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class RetencaoDoModeloNoAcervoTests(ConfiguracaoDbFixture banco, MinioContainerFixture minio)
    : IClassFixture<MinioContainerFixture>, IAsyncLifetime
{
    private readonly AcervoDosModelosDeTeste _acervo = new(banco, minio);
    public Task InitializeAsync() => _acervo.ProvisionarAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ModeloInativadoOuArquivoRetirado_MantemObjetoNoAcervo(bool retirar)
    {
        await using UniPlusDbContext db = _acervo.Contexto();
        ModeloDeDocumento modelo = AcervoDosModelosDeTeste.Criar(db);
        ArquivoDoModeloDeDocumento arquivo = await _acervo.ConfirmarAsync(modelo, "PDF");
        if (retirar) await _acervo.ConfirmarAsync(modelo, "DOCX");
        modelo.Ativar(AcervoDosModelosDeTeste.Relogio).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
        await _acervo.CopiarAsync(db, modelo.Id, arquivo.Id);
        AlterarModelo(modelo, arquivo, retirar);
        await db.SaveChangesAsync();
        using HttpResponseMessage resposta = await AcervoDosModelosDeTeste.LerAsync(_acervo.Endereco(arquivo));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await resposta.Content.ReadAsByteArrayAsync()).Should().Equal(AcervoDosModelosDeTeste.Conteudo);
    }

    private static void AlterarModelo(ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo, bool retirar)
    {
        if (retirar) modelo.Retirar(arquivo, AcervoDosModelosDeTeste.Relogio).IsSuccess.Should().BeTrue();
        else modelo.Inativar();
    }
}
