namespace Unifesspa.UniPlus.Verificador.Armazenamento;

using Microsoft.Extensions.Options;

using Minio;

using Unifesspa.UniPlus.Verificador.Configuracao;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>O armazenamento de cada destino sobre o MinIO.</summary>
public sealed class ArmazenamentoMinioPorDestino : IArmazenamentoPorDestino
{
    private readonly ArmazenamentoMinio _padrao;
    private readonly ArmazenamentoMinio _termosDaBanca;
    private readonly bool _termosConfigurados;

    public ArmazenamentoMinioPorDestino(IMinioClient minio, IOptions<VerificadorOptions> options)
    {
        ArgumentNullException.ThrowIfNull(minio);
        ArgumentNullException.ThrowIfNull(options);

        ArmazenamentoOptions armazenamento = options.Value.Armazenamento;
        _termosConfigurados = armazenamento.TermosConfigurados;
        _padrao = new ArmazenamentoMinio(minio, new ParDeBuckets(armazenamento.BucketEnvios, armazenamento.BucketArquivos));
        _termosDaBanca = new ArmazenamentoMinio(
            minio, new ParDeBuckets(armazenamento.BucketEnviosDosTermos, armazenamento.BucketArquivosDosTermos));
    }

    public IArmazenamentoDeArquivos De(DestinoDoResultado destino)
    {
        if (destino == DestinoDoResultado.TermosDaBanca && !_termosConfigurados)
        {
            throw new ArmazenamentoException("O armazenamento dos termos da banca está indisponível por configuração incompleta.");
        }

        return destino == DestinoDoResultado.TermosDaBanca ? _termosDaBanca : _padrao;
    }
}
