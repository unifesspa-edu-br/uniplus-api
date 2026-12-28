namespace Unifesspa.UniPlus.Infrastructure.Core.Storage;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Storage;

/// <summary>O mesmo acesso dos arquivos verificados, sobre os buckets e a credencial dos termos.</summary>
public sealed class ArmazenamentoDosTermosDaBanca(IStorageService storage, ArquivosVerificadosOptions opcoes) : IArmazenamentoDosTermosDaBanca
{
    /// <summary>Seção de configuração dos buckets e da credencial dos termos.</summary>
    public const string SectionName = "TermosDaBanca";

    private readonly ArmazenamentoDosArquivosVerificados _acesso = new(storage, Options.Create(opcoes));

    public bool Disponivel => true;

    public Task<string> GerarUrlDeEnvioAsync(string chaveDeEnvio, string contentType, TimeSpan expiracao, CancellationToken cancellationToken = default) =>
        _acesso.GerarUrlDeEnvioAsync(chaveDeEnvio, contentType, expiracao, cancellationToken);

    public Task<string> GerarUrlDeLeituraAsync(string chaveDefinitiva, string nomeDoArquivo, TimeSpan expiracao, CancellationToken cancellationToken = default) =>
        _acesso.GerarUrlDeLeituraAsync(chaveDefinitiva, nomeDoArquivo, expiracao, cancellationToken);

    public Task RemoverAsync(string chaveDefinitiva, CancellationToken cancellationToken = default) =>
        _acesso.RemoverAsync(chaveDefinitiva, cancellationToken);
}
