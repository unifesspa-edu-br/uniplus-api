namespace Unifesspa.UniPlus.Configuracao.Infrastructure.ExternalServices;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class AcervoDosModelosService(
    Func<IStorageService> storage, IOptions<StorageOptions> storageOptions,
    IOptions<AcervoPublicoOptions> acervoOptions) : IAcervoDosModelos
{
    public Uri EnderecoDe(string chave)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chave);
        string endereco = acervoOptions.Value.EnderecoBase is { Length: > 0 } valor
            ? valor : throw new InvalidOperationException("AcervoPublico:EnderecoBase não configurado.");
        return new Uri($"{endereco.TrimEnd('/')}/{chave.TrimStart('/')}", UriKind.Absolute);
    }

    public async Task CopiarAsync(ArquivoDoModeloDeDocumento arquivo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        string bucket = acervoOptions.Value.Bucket is { Length: > 0 } valor
            ? valor : throw new InvalidOperationException("AcervoPublico:Bucket não configurado.");
        Dictionary<string, string> procedencia = new(StringComparer.Ordinal) { ["sha256"] = arquivo.HashSha256! };
        ApresentacaoDoObjetoPublico apresentacao = new(arquivo.TipoDeMidia, arquivo.NomeArquivo, procedencia, DisposicaoDoObjetoPublico.ParaBaixar);
        await storage().CopiarComoObjetoPublicoAsync(BucketDosArquivosEnviados.De(storageOptions.Value),
            arquivo.ObjectKeyConfirmado!, bucket, arquivo.ChaveNoAcervoPublico, apresentacao, cancellationToken).ConfigureAwait(false);
    }
}
