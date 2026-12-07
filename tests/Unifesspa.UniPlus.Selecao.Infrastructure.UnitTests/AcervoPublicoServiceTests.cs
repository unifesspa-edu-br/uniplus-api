namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices;

public sealed class AcervoPublicoServiceTests
{
    [Fact]
    public async Task CopiarAsync_DocumentoConfirmado_LeDoBucketDefinitivo()
    {
        IStorageService storage = Substitute.For<IStorageService>();
        AcervoPublicoService acervo = new(() => storage,
            Options.Create(new ArquivosVerificadosOptions { BucketDefinitivo = "definitivo" }),
            Options.Create(new AcervoPublicoOptions { Bucket = "publico" }));
        DocumentoNoAcervo documento = new("application/pdf", "edital.pdf", Guid.NewGuid(), Guid.NewGuid(), new string('a', 64));

        await acervo.CopiarAsync("documento", "acervo", documento);

        await storage.Received(1).CopiarComoObjetoPublicoAsync("definitivo", "documento", "publico", "acervo",
            Arg.Is<ApresentacaoDoObjetoPublico>(a => a.ContentType == documento.ContentType), Arg.Any<CancellationToken>());
    }
}
