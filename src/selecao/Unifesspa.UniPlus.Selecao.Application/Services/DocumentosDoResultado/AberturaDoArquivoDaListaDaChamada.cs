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
/// Autoriza, registra a leitura de cada inscrição e emite o endereço temporário de um arquivo da lista do resultado da chamada. Abrir exige
/// publicar os documentos da fase e consultar os dados identificadores e os sensíveis; sem uma delas, o resultado não é encontrado.
/// </summary>
public sealed class AberturaDoArquivoDaListaDaChamada(ConsultaDaListaDaChamada lista, ConsultaDoDocumentoDoResultado consulta,
    AcessoAosArquivosDoResultado acesso, IArmazenamentoDosArquivosVerificados armazenamento, TimeProvider relogio)
{
    internal async Task<Result<AcessoDocumentoAPublicarDto>> AbrirAsync(
        ObterAcessoAoArquivoDaListaDaChamadaQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ObterListaDaChamadaQuery daLista = new(query.ProcessoSeletivoId, query.FaseId, query.ChamadaId, query.ProdutoId, query.DocumentoId);
        Result<ChamadaLocalizada> chamada = await lista.LocalizarAsync(daLista, cancellationToken).ConfigureAwait(false);
        if (chamada.IsFailure) return Result<AcessoDocumentoAPublicarDto>.Failure(chamada.Error!);
        Result<DecisaoPermitida> decisao = await acesso
            .DecidirAsync(chamada.Value!.Origem.Fase, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (decisao.IsFailure) return Result<AcessoDocumentoAPublicarDto>.Failure(decisao.Error!);
        Result<DocumentoDoResultado> documento = await lista.ObterDocumentoAsync(chamada.Value!, daLista, cancellationToken).ConfigureAwait(false);
        return documento.IsFailure
            ? Result<AcessoDocumentoAPublicarDto>.Failure(documento.Error!)
            : await AbrirDoDocumentoAsync(documento.Value!, query.ArquivoId, decisao.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AcessoDocumentoAPublicarDto>> AbrirDoDocumentoAsync(
        DocumentoDoResultado documento, Guid arquivoId, DecisaoPermitida decisao, CancellationToken cancellationToken)
    {
        Result<(ArquivoDoResultado Arquivo, DocumentoAPublicar Gravado)> arquivo = await consulta
            .ObterArquivoAsync(documento, arquivoId, cancellationToken).ConfigureAwait(false);
        if (arquivo.IsFailure) return Result<AcessoDocumentoAPublicarDto>.Failure(arquivo.Error!);
        await acesso.RegistrarLeituraAsync(decisao, arquivo.Value.Arquivo.InscricaoIds, cancellationToken).ConfigureAwait(false);
        return await ObterAcessoDocumentoAPublicarQueryHandler
            .AssinarLeituraAsync(arquivo.Value.Gravado, armazenamento, relogio, cancellationToken).ConfigureAwait(false);
    }
}
