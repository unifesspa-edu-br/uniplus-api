namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using AwesomeAssertions;

public sealed class ChaveDoArquivoEnviadoTests
{
    [Theory]
    [InlineData("confirmada", "etiqueta", "confirmada")]
    [InlineData(null, "etiqueta", "prevista")]
    [InlineData(null, null, null)]
    public void ObterChaveDefinitivaARemover_ConformeEnvioEConfirmacao_DevolveChave(
        string? confirmada, string? etag, string? esperada)
    {
        IArquivoEnviado arquivo = new ArquivoDeTeste(confirmada, etag);

        arquivo.ObterChaveDefinitivaARemover().Should().Be(esperada);
    }

    private sealed record ArquivoDeTeste(string? ObjectKeyConfirmado, string? ETag) : IArquivoEnviado
    {
        public Guid Id => Guid.Empty;
        public string ObjectKey => "envio";
        public string TipoDeMidia => "application/pdf";
        public string ChaveDefinitivaPrevista => "prevista";
        public FormatoDeArquivo FormatoDoConteudo => FormatoDeArquivo.Pdf;
        public long TamanhoMaximoBytes => LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes;
    }
}
