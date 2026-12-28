namespace Unifesspa.UniPlus.Verificador.UnitTests;

using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Verificador.Hosting;

/// <summary>As chaves obrigatórias das opções do verificador, com valores de teste que não apontam para serviço algum.</summary>
internal static class ConfiguracaoMinimaDoVerificador
{
    public static readonly string[] Argumentos =
    [
        "--Verificador:Armazenamento:Endpoint=minio:9000",
        "--Verificador:Armazenamento:AccessKey=acesso-de-teste",
        "--Verificador:Armazenamento:SecretKey=segredo-de-teste",
        "--Verificador:Armazenamento:BucketEnvios=envios",
        "--Verificador:Armazenamento:BucketArquivos=arquivos",
        "--Verificador:Armazenamento:BucketEnviosDosTermos=envios-dos-termos",
        "--Verificador:Armazenamento:BucketArquivosDosTermos=arquivos-dos-termos",
        "--Verificador:RabbitMq:Host=rabbit",
    ];

    /// <summary>O host do verificador pelo caminho de produção, com o relógio do sistema em microssegundos, sem iniciá-lo.</summary>
    public static IHost Construir() => ComposicaoDoVerificador.Construir(Argumentos, RelogioEmMicrossegundos.DoSistema);
}
