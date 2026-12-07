namespace Unifesspa.UniPlus.Configuracao.Infrastructure.ExternalServices;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class AcervoDosModelosService(
    Func<IStorageService> storage, IOptions<StorageOptions> storageOptions,
    IOptions<AcervoPublicoOptions> acervoOptions) : IAcervoDosModelos
{
    public Uri EnderecoDe(string chave) => acervoOptions.Value.EnderecoDe(chave);

    public async Task CopiarAsync(ArquivoDoModeloDeDocumento arquivo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        string bucket = acervoOptions.Value.Bucket is { Length: > 0 } valor
            ? valor : throw new InvalidOperationException("AcervoPublico:Bucket não configurado.");
        // Identificadores e hash, nunca dado pessoal: o objeto é lido por qualquer um.
        Dictionary<string, string> procedencia = new(StringComparer.Ordinal)
        {
            ["modelo-de-documento-id"] = arquivo.ModeloDeDocumentoId.ToString("D"),
            ["arquivo-do-modelo-id"] = arquivo.Id.ToString("D"),
            ["sha256"] = arquivo.HashSha256!,
        };
        ApresentacaoDoObjetoPublico apresentacao = new(arquivo.TipoDeMidia, arquivo.NomeArquivo, procedencia, DisposicaoDoObjetoPublico.ParaBaixar);
        await storage().CopiarComoObjetoPublicoAsync(BucketDosArquivosEnviados.De(storageOptions.Value),
            arquivo.ObjectKeyConfirmado!, bucket, arquivo.ChaveNoAcervoPublico, apresentacao, cancellationToken).ConfigureAwait(false);
    }
}
