namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Autoriza, registra a leitura de cada inscrição e emite o endereço temporário do PDF assinado da lista do resultado da chamada. Abrir exige
/// publicar os documentos da fase e consultar os dados identificadores e os sensíveis; sem uma delas, o resultado não é encontrado.
/// </summary>
public sealed class AberturaDoAssinadoDaLista(ConsultaDaListaDaChamada consulta, AssinadoDaListaDaChamada lista,
    AcessoAosArquivosDoResultado acesso, AberturaDoAssinadoDoResultado abertura, IArmazenamentoDosArquivosVerificados armazenamento,
    TimeProvider relogio)
{
    internal async Task<Result<AcessoDocumentoAPublicarDto>> AbrirAsync(
        ObterAcessoAoAssinadoDaListaQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<ChamadaLocalizada> chamada = await consulta.LocalizarAsync(query.Lista, cancellationToken).ConfigureAwait(false);
        if (chamada.IsFailure) return Result<AcessoDocumentoAPublicarDto>.Failure(chamada.Error!);
        Result<DecisaoPermitida> decisao = await acesso
            .DecidirAsync(chamada.Value!.Origem.Fase, query.Lista.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return decisao.IsFailure
            ? Result<AcessoDocumentoAPublicarDto>.Failure(decisao.Error!)
            : await AbrirAutorizadoAsync(query, chamada.Value!, decisao.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AcessoDocumentoAPublicarDto>> AbrirAutorizadoAsync(ObterAcessoAoAssinadoDaListaQuery query,
        ChamadaLocalizada chamada, DecisaoPermitida decisao, CancellationToken cancellationToken)
    {
        Result<PdfParaAssinar> pdf = await lista
            .ObterDaChamadaAsync(chamada, query.Lista, query.ArquivoId, cancellationToken).ConfigureAwait(false);
        if (pdf.IsFailure) return Result<AcessoDocumentoAPublicarDto>.Failure(pdf.Error!);
        Result<(ArquivoDoResultado Arquivo, DocumentoAPublicar Assinado)> assinado = await abertura
            .ObterAsync(pdf.Value!, query.AssinadoId, cancellationToken).ConfigureAwait(false);
        if (assinado.IsFailure) return Result<AcessoDocumentoAPublicarDto>.Failure(assinado.Error!);
        await acesso.RegistrarLeituraAsync(decisao, assinado.Value.Arquivo.InscricaoIds, cancellationToken).ConfigureAwait(false);
        return await ObterAcessoDocumentoAPublicarQueryHandler
            .AssinarLeituraAsync(assinado.Value.Assinado, armazenamento, relogio, cancellationToken).ConfigureAwait(false);
    }
}
