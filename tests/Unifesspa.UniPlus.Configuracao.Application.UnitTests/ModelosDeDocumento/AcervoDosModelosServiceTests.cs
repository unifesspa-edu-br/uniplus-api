namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.ModelosDeDocumento;

using AwesomeAssertions;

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
        AcervoDosModelosService acervo = new(() => storage, Options.Create(new ArquivosVerificadosOptions { BucketDefinitivo = "definitivo" }),
            Options.Create(new AcervoPublicoOptions { Bucket = "publico" }));
        ArquivoDoModeloDeDocumento arquivo = CriarArquivo(formato);
        await acervo.CopiarAsync(arquivo, default);
        await storage.Received(1).CopiarComoObjetoPublicoAsync("definitivo", arquivo.ObjectKeyConfirmado!, "publico",
            arquivo.ChaveNoAcervoPublico, Arg.Is<ApresentacaoDoObjetoPublico>(a => a.Disposicao == DisposicaoDoObjetoPublico.ParaBaixar
                && a.ContentType == arquivo.TipoDeMidia && a.NomeDeApresentacao == arquivo.NomeArquivo), default);
    }

    [Fact]
    public async Task CopiarAsync_ArquivoPendente_RecusaCopia()
    {
        IStorageService storage = Substitute.For<IStorageService>();
        AcervoDosModelosService acervo = new(() => storage, Options.Create(new ArquivosVerificadosOptions { BucketDefinitivo = "definitivo" }),
            Options.Create(new AcervoPublicoOptions { Bucket = "publico" }));
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", TimeProvider.System, TimeSpan.FromMinutes(1)).Value!;
        Func<Task> copiar = () => acervo.CopiarAsync(arquivo, default);
        await copiar.Should().ThrowAsync<InvalidOperationException>();
        await storage.DidNotReceiveWithAnyArgs().CopiarComoObjetoPublicoAsync(default!, default!, default!, default!, default!, default);
    }

    private static ArquivoDoModeloDeDocumento CriarArquivo(string formato)
    {
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "modelo", relogio, TimeSpan.FromMinutes(1)).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), relogio.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        return arquivo;
    }
}
