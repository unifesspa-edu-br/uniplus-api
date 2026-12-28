namespace Unifesspa.UniPlus.Verificador.Armazenamento;

using Microsoft.Extensions.Options;

using Minio;

using Unifesspa.UniPlus.Verificador.Configuracao;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>O armazenamento de cada destino sobre o MinIO.</summary>
public sealed class ArmazenamentoMinioPorDestino : IArmazenamentoPorDestino
{
    private readonly ArmazenamentoMinio _padrao;

    public ArmazenamentoMinioPorDestino(IMinioClient minio, IOptions<VerificadorOptions> options)
    {
        ArgumentNullException.ThrowIfNull(minio);
        ArgumentNullException.ThrowIfNull(options);

        ArmazenamentoOptions armazenamento = options.Value.Armazenamento;
        _padrao = new ArmazenamentoMinio(minio, new ParDeBuckets(armazenamento.BucketEnvios, armazenamento.BucketArquivos));
    }

    public IArmazenamentoDeArquivos De(DestinoDoResultado destino) => _padrao;
}
