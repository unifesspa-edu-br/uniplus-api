namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.ModelosDeDocumento;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class AcervoDosModelosServiceTests
{
    [Theory]
    [InlineData("PDF")]
    [InlineData("DOCX")]
    [InlineData("XLSX")]
    [InlineData("ODT")]
    [InlineData("ODS")]
    public async Task CopiarAsync_FormatoAceito_SolicitaEntregaParaBaixar(string formato)
    {
        IStorageService storage = Substitute.For<IStorageService>();
        AcervoDosModelosService acervo = new(() => storage, Options.Create(new StorageOptions { BucketName = "privado" }),
            Options.Create(new AcervoPublicoOptions { Bucket = "publico" }));
        ArquivoDoModeloDeDocumento arquivo = CriarArquivo(formato);
        await acervo.CopiarAsync(arquivo, default);
        await storage.Received(1).CopiarComoObjetoPublicoAsync("privado", arquivo.ObjectKeyConfirmado!, "publico",
            arquivo.ChaveNoAcervoPublico, Arg.Is<ApresentacaoDoObjetoPublico>(a => a.Disposicao == DisposicaoDoObjetoPublico.ParaBaixar
                && a.ContentType == arquivo.TipoDeMidia && a.NomeDeApresentacao == arquivo.NomeArquivo), default);
    }

    private static ArquivoDoModeloDeDocumento CriarArquivo(string formato)
    {
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "modelo", relogio, TimeSpan.FromMinutes(1)).Value!;
        modelo.RegistrarConfirmacao(arquivo, 42, "hash", relogio);
        return arquivo;
    }
}
