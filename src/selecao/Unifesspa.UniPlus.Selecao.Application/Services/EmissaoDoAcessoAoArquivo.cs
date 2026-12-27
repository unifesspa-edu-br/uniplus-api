namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
using Domain.Enums;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A URL assinada de leitura de um arquivo verificado, a mesma resposta para o candidato que abre o próprio documento, para
/// quem opera o processo e para a banca: só o arquivo verificado sai do armazenamento, com o nome que a tela de cada um mostra.
/// Quem chama já decidiu se a pessoa pode ler este arquivo.
/// </summary>
public sealed class EmissaoDoAcessoAoArquivo
{
    private readonly DocumentosEnviadosDaInscricao _documentos;
    private readonly IArquivoDoCandidatoStorage _storage;
    private readonly TimeProvider _clock;

    public EmissaoDoAcessoAoArquivo(DocumentosEnviadosDaInscricao documentos, IArquivoDoCandidatoStorage storage, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(clock);

        _documentos = documentos;
        _storage = storage;
        _clock = clock;
    }

    public async Task<Result<AcessoArquivoDoCandidatoDto>> EmitirAsync(
        ArquivoDaApresentacao arquivo, FormaDeEntregaDoArquivo forma, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arquivo);

        if (arquivo.Situacao != SituacaoDoArquivoDoCandidato.Verificado || arquivo.ChaveDefinitiva is null)
        {
            return Result<AcessoArquivoDoCandidatoDto>.Failure(ArquivoDaApresentacao.NaoVerificado);
        }

        string? nome = await NomeParaDownloadAsync(arquivo, cancellationToken).ConfigureAwait(false);

        // O arquivo saiu da inscrição entre a busca e a releitura: para quem pede é o mesmo que não existir.
        return nome is null
            ? Result<AcessoArquivoDoCandidatoDto>.Failure(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado)
            : await EmitirComONomeAsync(arquivo.ChaveDefinitiva, nome, arquivo.TipoDeMidia, forma, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>O nome que a listagem da inscrição informa para o arquivo: o download usa o mesmo nome que a tela mostra.</summary>
    private async Task<string?> NomeParaDownloadAsync(ArquivoDaApresentacao arquivo, CancellationToken cancellationToken)
    {
        return await _documentos.NomeParaDownloadAsync(arquivo.InscricaoId, arquivo.Id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Emite o acesso para a banca, que vê o arquivo pelo rótulo: o nome é o rótulo com a extensão do formato, sem o nome que a
    /// pessoa deu ao arquivo. Quem chama já conferiu que o arquivo está verificado e que a pessoa pode abri-lo.
    /// </summary>
    internal Task<Result<AcessoArquivoDoCandidatoDto>> EmitirComORotuloAsync(ArquivoDaApresentacao arquivo, string chave, string rotulo,
        FormaDeEntregaDoArquivo forma, CancellationToken cancellationToken) =>
        EmitirComONomeAsync(chave, $"{rotulo}.{FormatosDoArquivoDoCandidato.Extensao(arquivo.Formato)}", arquivo.TipoDeMidia, forma,
            cancellationToken);

    /// <summary>
    /// Emite o acesso com o nome que quem chama mostra para o arquivo. Quem chama já conferiu que o arquivo está verificado e que a pessoa
    /// pode abri-lo.
    /// </summary>
    internal async Task<Result<AcessoArquivoDoCandidatoDto>> EmitirComONomeAsync(
        string chave, string nome, string tipoDeMidia, FormaDeEntregaDoArquivo forma, CancellationToken cancellationToken)
    {
        DateTimeOffset emitidoEm = _clock.GetUtcNow();
        string url = await (forma == FormaDeEntregaDoArquivo.ParaVer
            ? _storage.GerarUrlDeVisualizacaoAsync(chave, nome, tipoDeMidia, PrazosDoArquivoEnviado.Leitura, cancellationToken)
            : _storage.GerarUrlLeituraAsync(chave, nome, PrazosDoArquivoEnviado.Leitura, cancellationToken)).ConfigureAwait(false);

        return Result<AcessoArquivoDoCandidatoDto>.Success(
            new AcessoArquivoDoCandidatoDto(new Uri(url, UriKind.Absolute), emitidoEm.Add(PrazosDoArquivoEnviado.Leitura)));
    }
}
