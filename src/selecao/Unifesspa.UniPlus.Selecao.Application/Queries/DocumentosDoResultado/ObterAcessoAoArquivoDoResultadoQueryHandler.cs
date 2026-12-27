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
/// endereço: quem o tem abre o arquivo sem passar de novo pela autorização.
/// </summary>
public static class ObterAcessoAoArquivoDoResultadoQueryHandler
{
    [NonTransactional]
    public static async Task<Result<AcessoDocumentoAPublicarDto>> Handle(
        ObterAcessoAoArquivoDoResultadoQuery query, AcessoAosArquivosDoResultado acesso, ConsultaDoDocumentoDoResultado consulta,
        IArmazenamentoDosArquivosVerificados armazenamento, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(consulta);
        ArgumentNullException.ThrowIfNull(armazenamento);
        ArgumentNullException.ThrowIfNull(relogio);
        Result<DecisaoPermitida> decisao = await acesso.DecidirAsync(query.Item.Fase, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (decisao.IsFailure) return Result<AcessoDocumentoAPublicarDto>.Failure(decisao.Error!);
        Result<(ArquivoDoResultado Arquivo, DocumentoAPublicar Gravado)> lido = await consulta.ObterArquivoAsync(query, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<AcessoDocumentoAPublicarDto>.Failure(lido.Error!);
        await acesso.RegistrarLeituraAsync(decisao.Value!, lido.Value.Arquivo.InscricaoIds, cancellationToken).ConfigureAwait(false);
        return await ObterAcessoDocumentoAPublicarQueryHandler
            .AssinarLeituraAsync(lido.Value.Gravado, armazenamento, relogio, cancellationToken).ConfigureAwait(false);
    }
}
