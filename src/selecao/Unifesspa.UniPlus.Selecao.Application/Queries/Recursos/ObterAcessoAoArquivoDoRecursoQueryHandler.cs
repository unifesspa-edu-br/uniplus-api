namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Abre o arquivo verificado do recurso da própria pessoa, inclusive o que ela retirou e consta de versão enviada. Cada emissão é
/// registrada (quem, qual arquivo, quando), sem a URL nem a chave.
/// </summary>
public static partial class ObterAcessoAoArquivoDoRecursoQueryHandler
{
    public static async Task<Result<AcessoArquivoDoCandidatoDto>> Handle(
        ObterAcessoAoArquivoDoRecursoQuery query, LeituraDoArquivoDoRecurso leitura, EmissaoDoAcessoAoArquivo emissao,
        DocumentosAReenviarDaPessoa documentosAReenviar, IUserContext userContext, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(emissao);
        ArgumentNullException.ThrowIfNull(userContext);
        Result<ArquivoLidoDoRecurso> lido = await leitura
            .ParaAbrirAsync(query.ProcessoSeletivoId, query.PrazoId, query.ArquivoId, cancellationToken).ConfigureAwait(false);

        return lido.IsFailure
            ? Result<AcessoArquivoDoCandidatoDto>.Failure(lido.Error!)
            : await EmitirERegistrarAsync(lido.Value!, emissao, documentosAReenviar, userContext, logger, cancellationToken).ConfigureAwait(false);
    }

    // Só o arquivo que passou na verificação tem chave definitiva, e ele a conserva depois de retirado; o recusado nunca a teve.
    private static async Task<Result<AcessoArquivoDoCandidatoDto>> EmitirERegistrarAsync(
        ArquivoLidoDoRecurso lido, EmissaoDoAcessoAoArquivo emissao, DocumentosAReenviarDaPessoa documentosAReenviar,
        IUserContext userContext, ILogger logger, CancellationToken cancellationToken)
    {
        if (lido.Arquivo.ChaveDefinitiva is not { } chave)
        {
            return Result<AcessoArquivoDoCandidatoDto>.Failure(SituacaoDoArquivoNoRecurso.RecusaDaAbertura(lido.Arquivo));
        }

        string nome = await NomeParaDownloadAsync(lido, documentosAReenviar, cancellationToken).ConfigureAwait(false);
        Result<AcessoArquivoDoCandidatoDto> acesso = await emissao.EmitirComONomeAsync(
            chave, nome, lido.Arquivo.TipoDeMidia, FormaDeEntregaDoArquivo.ParaBaixar, cancellationToken).ConfigureAwait(false);
        if (acesso.IsSuccess)
        {
            LogAcessoEmitido(logger, userContext.UserId ?? string.Empty, lido.Arquivo.Id, acesso.Value!.ExpiraEm - PrazosDoArquivoEnviado.Leitura);
        }

        return acesso;
    }

    // O arquivo retirado já não tem documento, e o nome vem da exigência.
    private static async Task<string> NomeParaDownloadAsync(
        ArquivoLidoDoRecurso lido, DocumentosAReenviarDaPessoa documentosAReenviar, CancellationToken cancellationToken)
    {
        string documento = lido.DoRecurso.DocumentoDe(lido.Arquivo)?.NomeDoDocumento
            ?? await documentosAReenviar.NomeDoDocumentoAsync(
                lido.Situacao.Resultado, lido.DoRecurso.ExigenciaDe(lido.Arquivo), cancellationToken).ConfigureAwait(false);

        return ArquivoDaApresentacaoDto.NomeDeDownload(lido.Arquivo, documento, lido.DoRecurso.RotuloDe(lido.Arquivo))!;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Acesso de leitura ao arquivo {ArquivoId} do recurso emitido à própria pessoa {Usuario} em {EmitidoEm}")]
    private static partial void LogAcessoEmitido(ILogger logger, string usuario, Guid arquivoId, DateTimeOffset emitidoEm);
}
