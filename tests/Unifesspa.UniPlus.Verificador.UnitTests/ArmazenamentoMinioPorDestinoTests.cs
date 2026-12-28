namespace Unifesspa.UniPlus.Verificador.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Minio;

using NSubstitute;

using Unifesspa.UniPlus.Verificador.Armazenamento;
using Unifesspa.UniPlus.Verificador.Configuracao;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class ArmazenamentoMinioPorDestinoTests
{
    [Fact(DisplayName = "Os termos das bancas têm armazenamento próprio, e os demais destinos usam o mesmo")]
    public void De_TermosDaBanca_UsaArmazenamentoProprio()
    {
        ArmazenamentoMinioPorDestino porDestino = new(Substitute.For<IMinioClient>(), Options.Create(new VerificadorOptions
        {
            Armazenamento = { BucketEnvios = "envios", BucketArquivos = "arquivos", BucketEnviosDosTermos = "termos", BucketArquivosDosTermos = "termos-verificados" },
        }));

        IArmazenamentoDeArquivos dosDemais = porDestino.De(DestinoDoResultado.Selecao);

        porDestino.De(DestinoDoResultado.DocumentosAPublicar).Should().BeSameAs(dosDemais);
        porDestino.De(DestinoDoResultado.TermosDaBanca).Should().NotBeSameAs(dosDemais);
    }
}
