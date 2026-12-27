namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Acha um documento do resultado gerado de um cálculo pelo item do edital, diz em que pé está a geração e separa um arquivo dele para ser
/// aberto.
/// </summary>
/// <remarks>
/// Não autoriza. O documento que não existe, o de outro item e o de outra origem recebem a mesma recusa do processo que não existe.
/// </remarks>
public sealed class ConsultaDoDocumentoDoResultado(ConfiguracaoVigenteDoProcesso configuracoes, IDocumentosDoResultadoRepository documentos,
    IDocumentoAPublicarRepository gravados, AcessoAosArquivosDoResultado acesso, TimeProvider relogio)
{
    private static readonly DomainError NaoGerado = new(
        PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado, "O documento do resultado não está pronto, e não há arquivo para abrir.");

    internal async Task<Result<DocumentoDoResultadoDto>> ObterAsync(ObterDocumentoDoResultadoQuery query, CancellationToken cancellationToken)
    {
        Result<DocumentoDoResultado> lido = await DoItemAsync(
            query.ProcessoSeletivoId, query.Item, query.DocumentoId, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<DocumentoDoResultadoDto>.Failure(lido.Error!);
        DocumentoDoResultado documento = lido.Value!;
        bool podeAbrir = await acesso.PodeAsync(query.Item.Fase, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow();
        IReadOnlyList<ArquivoDoDocumentoDoResultadoDto> arquivos = await ArquivosAsync(documento, instante, cancellationToken).ConfigureAwait(false);
        return Result<DocumentoDoResultadoDto>.Success(NaResposta(documento, arquivos, podeAbrir, instante));
    }

    // O documento substituído guarda os arquivos, que já não valem.
    private async Task<IReadOnlyList<ArquivoDoDocumentoDoResultadoDto>> ArquivosAsync(
        DocumentoDoResultado documento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (documento.SituacaoEm(instante) != SituacaoDoDocumentoDoResultado.Pronto) return [];
        Guid[] ids = [.. documento.Arquivos.Select(static arquivo => arquivo.DocumentoAPublicarId)];
        IReadOnlyList<DocumentoAPublicar> dosArquivos = await gravados
            .ListarDoProcessoAsync(documento.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        return [.. documento.Arquivos.Join(dosArquivos, static arquivo => arquivo.DocumentoAPublicarId, static gravado => gravado.Id, NaResposta)];
    }

    /// <returns>O arquivo e o registro dele no armazenamento, ou a recusa quando o documento não está pronto ou não tem o arquivo.</returns>
    internal async Task<Result<(ArquivoDoResultado Arquivo, DocumentoAPublicar Gravado)>> ObterArquivoAsync(
        ObterAcessoAoArquivoDoResultadoQuery query, CancellationToken cancellationToken)
    {
        Result<DocumentoDoResultado> lido = await DoItemAsync(
            query.ProcessoSeletivoId, query.Item, query.DocumentoId, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<(ArquivoDoResultado, DocumentoAPublicar)>.Failure(lido.Error!);
        if (lido.Value!.Situacao != SituacaoDoDocumentoDoResultado.Pronto) return Result<(ArquivoDoResultado, DocumentoAPublicar)>.Failure(NaoGerado);
        if (lido.Value.Arquivos.SingleOrDefault(arquivo => arquivo.Id == query.ArquivoId) is not { } arquivo)
            return Result<(ArquivoDoResultado, DocumentoAPublicar)>.Failure(AcessoAoProcesso.NaoEncontrado());
        IReadOnlyList<DocumentoAPublicar> gravado = await gravados.ListarDoProcessoAsync(
            query.ProcessoSeletivoId, [arquivo.DocumentoAPublicarId], cancellationToken).ConfigureAwait(false);
        return Result<(ArquivoDoResultado, DocumentoAPublicar)>.Success((arquivo, gravado.Single()));
    }

    private async Task<Result<DocumentoDoResultado>> DoItemAsync(
        Guid processoId, ItemDaClassificacao item, Guid documentoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(processoId, item.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) return Result<DocumentoDoResultado>.Failure(lida.Error!);
        string doEdital = LeituraDaOcorrenciaDoItem.Chave(item.ProdutoId, lida.Value!);
        return await documentos.ObterDeCalculoDoItemAsync(processoId, doEdital, documentoId, cancellationToken).ConfigureAwait(false) is { } documento
            ? Result<DocumentoDoResultado>.Success(documento)
            : Result<DocumentoDoResultado>.Failure(AcessoAoProcesso.NaoEncontrado());
    }

    private static DocumentoDoResultadoDto NaResposta(
        DocumentoDoResultado documento, IReadOnlyList<ArquivoDoDocumentoDoResultadoDto> arquivos, bool podeAbrir, DateTimeOffset instante) => new(
        documento.Id, documento.CalculoId, CodigoComRotulo<SituacaoDoDocumentoDoResultado>.De(documento.SituacaoEm(instante)),
        documento.FalhaEm(instante) is { } falha ? CodigoComRotulo<FalhaNaGeracaoDoDocumento>.De(falha) : null,
        documento.PedidoEm, documento.GeradoEm, podeAbrir, arquivos,
        [.. documento.AssinantesAptos().Select(static apto => new AssinanteDoDocumentoDoResultadoDto(apto.Posicao, apto.Nome))]);

    private static ArquivoDoDocumentoDoResultadoDto NaResposta(ArquivoDoResultado arquivo, DocumentoAPublicar gravado) => new(
        arquivo.Id, gravado.NomeArquivo, CodigoComRotulo<AnexoDoResultado>.De(arquivo.Anexo),
        CodigoComRotulo<FormatoDeDocumento>.De(arquivo.Formato), arquivo.Parte, arquivo.TotalDePartes, gravado.TamanhoBytes!.Value);
}
