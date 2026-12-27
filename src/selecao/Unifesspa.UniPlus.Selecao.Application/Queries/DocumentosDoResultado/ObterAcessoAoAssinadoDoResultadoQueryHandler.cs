namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using Wolverine.Attributes;

/// <summary>
/// Decide as permissões de consultar os dados antes de ler o documento e registra a leitura de cada inscrição do arquivo antes de emitir o
/// endereço, como na abertura do PDF gerado, que mostra os mesmos dados.
/// </summary>
public static class ObterAcessoAoAssinadoDoResultadoQueryHandler
{
    [NonTransactional]
    public static async Task<Result<AcessoDocumentoAPublicarDto>> Handle(
        ObterAcessoAoAssinadoDoResultadoQuery query, AcessoAosArquivosDoResultado acesso, AberturaDoAssinadoDoResultado abertura,
        IArmazenamentoDosArquivosVerificados armazenamento, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(abertura);
        ArgumentNullException.ThrowIfNull(armazenamento);
        ArgumentNullException.ThrowIfNull(relogio);
        Result<DecisaoPermitida> decisao = await acesso.DecidirAsync(query.Item.Fase, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (decisao.IsFailure) return Result<AcessoDocumentoAPublicarDto>.Failure(decisao.Error!);
        Result<(ArquivoDoResultado Arquivo, DocumentoAPublicar Assinado)> lido = await abertura.ObterAsync(query, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<AcessoDocumentoAPublicarDto>.Failure(lido.Error!);
        await acesso.RegistrarLeituraAsync(decisao.Value!, lido.Value.Arquivo.InscricaoIds, cancellationToken).ConfigureAwait(false);
        return await ObterAcessoDocumentoAPublicarQueryHandler
            .AssinarLeituraAsync(lido.Value.Assinado, armazenamento, relogio, cancellationToken).ConfigureAwait(false);
    }
}
