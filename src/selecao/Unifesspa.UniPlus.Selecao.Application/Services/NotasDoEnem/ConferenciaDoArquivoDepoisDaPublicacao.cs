namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using System.Security.Cryptography;

using Commands.NotasDoEnem;

using Domain.Errors;
using Domain.Interfaces;

using Kernel.Results;

/// <summary>
/// A recusa do arquivo de notas ainda não importado depois de publicado o resultado preliminar da classificação. A preparação
/// do arquivo a soma às outras recusas, antes do bloqueio do processo; o recebimento a decide, dentro do bloqueio.
/// </summary>
public sealed class ConferenciaDoArquivoDepoisDaPublicacao(ILoteDeNotasDoEnemRepository lotes, ConferenciaDoPreliminarDaClassificacao preliminar)
{
    internal static string HashDe(byte[] conteudo) => Convert.ToHexStringLower(SHA256.HashData(conteudo));

    /// <summary>Confere pelo conteúdo: o arquivo já importado não é recusado.</summary>
    public async Task<DomainError?> DoArquivoAsync(EscopoDeNotasDoEnem escopo, byte[] conteudo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(escopo);
        bool importado = await lotes.ObterImportacaoDoMesmoArquivoAsync(escopo.ProcessoSeletivoId, escopo.EtapaProcessoId,
            escopo.EdicaoCodigo, HashDe(conteudo), cancellationToken).ConfigureAwait(false) is not null;
        return importado ? null : await DoArquivoNovoAsync(escopo, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Confere o arquivo que já se sabe não importado.</summary>
    public async Task<DomainError?> DoArquivoNovoAsync(EscopoDeNotasDoEnem escopo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(escopo);
        Result<bool> publicado = await preliminar.JaPublicadoAsync(
            escopo.ProcessoSeletivoId, escopo.NumeroDaVersao, escopo.Configuracao, cancellationToken).ConfigureAwait(false);
        if (publicado.IsFailure)
        {
            return publicado.Error;
        }

        return publicado.Value
            ? new DomainError(NotasDoEnemErrorCodes.ArquivoDepoisDaPublicacao,
                "O resultado preliminar da classificação já foi publicado e o sistema não aceita um arquivo de notas diferente dos já importados.")
            : null;
    }
}
