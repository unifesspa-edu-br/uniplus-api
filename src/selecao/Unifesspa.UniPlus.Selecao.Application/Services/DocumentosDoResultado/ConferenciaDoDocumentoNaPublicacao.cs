namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Confere se um documento do resultado está pronto e ainda corresponde aos dados atuais, para ser publicado.</summary>
/// <remarks>Não autoriza e não lê o documento: quem chama o escolhe, e trava a origem dele ou lê tudo no mesmo instante.</remarks>
public sealed class ConferenciaDoDocumentoNaPublicacao(ConferenciaDosDadosDoDocumento dados, IDocumentoAPublicarRepository arquivos)
{
    private static readonly DomainError NaoGerado = new(
        PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado, "O documento do resultado deste item não está pronto.");

    private static readonly DomainError Desatualizado = new(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado,
        "O documento do resultado não corresponde mais aos dados atuais e terá de ser gerado de novo.");

    /// <param name="documento">O documento com os assinantes; nulo quando nenhum foi pedido.</param>
    /// <returns>O que impede publicar com o documento; nulo quando nada nele impede.</returns>
    internal async Task<DomainError?> RecusaAsync(DocumentoDoResultado? documento, DateTimeOffset instante, CancellationToken cancellationToken) =>
        documento?.SituacaoEm(instante) switch
        {
            SituacaoDoDocumentoDoResultado.Pronto when documento.VersaoDoModelo != documento.Origem.VersaoAtualDoModelo => Desatualizado,
            SituacaoDoDocumentoDoResultado.Pronto =>
                await dados.ContinuamOsMesmosAsync(documento, cancellationToken).ConfigureAwait(false) ? null : Desatualizado,
            SituacaoDoDocumentoDoResultado.Substituido => Desatualizado,
            _ => NaoGerado,
        };

    internal async Task<DomainError?> RecusaPorFaltaDeAssinadoAsync(DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. documento.Arquivos.Select(static arquivo => arquivo.DocumentoAPublicarId)];
        IReadOnlyList<DocumentoAPublicar> assinados = await arquivos
            .ListarAssinadosDosArquivosAsync(documento.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        return ArquivosAssinadosDoResultado.RecusaPorFaltas(documento,
            arquivo => ArquivosAssinadosDoResultado.UltimoConfirmado(arquivo, assinados) is not null);
    }
}
