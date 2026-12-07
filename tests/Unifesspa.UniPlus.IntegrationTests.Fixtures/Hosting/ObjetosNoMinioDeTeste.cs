namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using Minio;
using Minio.DataModel.Args;

public static class ObjetosNoMinioDeTeste
{
    public static async Task<string> EnviarAsync(this IMinioClient cliente, string bucket, string chave, Stream conteudo, string tipo)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        ArgumentNullException.ThrowIfNull(conteudo);
        if (!await cliente.BucketExistsAsync(new BucketExistsArgs().WithBucket(bucket)).ConfigureAwait(false))
            await cliente.MakeBucketAsync(new MakeBucketArgs().WithBucket(bucket)).ConfigureAwait(false);
        PutObjectArgs args = new PutObjectArgs().WithBucket(bucket).WithObject(chave)
            .WithStreamData(conteudo).WithObjectSize(conteudo.Length).WithContentType(tipo);
        await cliente.PutObjectAsync(args).ConfigureAwait(false);
        return $"{bucket}/{chave}";
    }

    public static async Task<Stream> LerAsync(this IMinioClient cliente, string bucket, string chave)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        MemoryStream conteudo = new();
        GetObjectArgs args = new GetObjectArgs().WithBucket(bucket).WithObject(chave)
            .WithCallbackStream(stream => stream.CopyTo(conteudo));
        await cliente.GetObjectAsync(args).ConfigureAwait(false);
        conteudo.Position = 0;
        return conteudo;
    }
}
