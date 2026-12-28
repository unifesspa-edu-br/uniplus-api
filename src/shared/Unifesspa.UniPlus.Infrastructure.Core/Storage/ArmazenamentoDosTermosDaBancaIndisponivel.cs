namespace Unifesspa.UniPlus.Infrastructure.Core.Storage;

using Unifesspa.UniPlus.Application.Abstractions.Storage;

internal sealed class ArmazenamentoDosTermosDaBancaIndisponivel : IArmazenamentoDosTermosDaBanca
{
    public bool Disponivel => false;

    public Task<string> GerarUrlDeEnvioAsync(string chaveDeEnvio, string contentType, TimeSpan expiracao, CancellationToken cancellationToken = default) =>
        throw Indisponivel();

    public Task<string> GerarUrlDeLeituraAsync(string chaveDefinitiva, string nomeDoArquivo, TimeSpan expiracao, CancellationToken cancellationToken = default) =>
        throw Indisponivel();

    public Task RemoverAsync(string chaveDefinitiva, CancellationToken cancellationToken = default) => throw Indisponivel();

    private static InvalidOperationException Indisponivel() => new("O armazenamento dos termos da banca está indisponível.");
}
