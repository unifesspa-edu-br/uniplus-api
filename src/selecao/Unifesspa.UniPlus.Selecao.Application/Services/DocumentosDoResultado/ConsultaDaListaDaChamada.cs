namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// Localiza a lista do resultado de uma chamada, decide o acesso e monta a resposta com os arquivos e a situação de cada um.
/// </summary>
/// <remarks>
/// A permissão de publicar os documentos da fase é decidida antes de qualquer leitura, e o que não existe ou não se pode ver recebe a mesma
/// recusa.
/// </remarks>
public sealed class ConsultaDaListaDaChamada(
    AcessoAPublicacaoDaChamada acesso, LocalizacaoDaChamada localizacao, IDocumentosDoResultadoRepository documentos,
    ConsultaDoDocumentoDoResultado consulta, AcessoAosArquivosDoResultado acessoArquivos, EnvioDosConvocados envios, TimeProvider relogio)
{
    internal async Task<Result<DocumentoDoResultadoDto>> ObterAsync(ObterListaDaChamadaQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<(ChamadaLocalizada Chamada, DocumentoDoResultado Documento)> lido = await LocalizarComDocumentoAsync(query, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<DocumentoDoResultadoDto>.Failure(lido.Error!);
        Result<bool> semEnvio = await SemEnvioAsync(lido.Value.Chamada, cancellationToken).ConfigureAwait(false);
        return semEnvio.IsFailure
            ? Result<DocumentoDoResultadoDto>.Failure(semEnvio.Error!)
            : Result<DocumentoDoResultadoDto>.Success(await ProjetarAsync(lido.Value.Chamada, lido.Value.Documento, semEnvio.Value, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Localiza a chamada da rota, depois de exigir a permissão de publicar; não decide os dados nem lê o documento.</summary>
    internal async Task<Result<ChamadaLocalizada>> LocalizarAsync(ObterListaDaChamadaQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<Guid> fase = await acesso
            .ExigirAsync(query.ProcessoSeletivoId, query.ChamadaId, query.ProdutoId, cancellationToken).ConfigureAwait(false);
        if (fase.IsFailure) return Result<ChamadaLocalizada>.Failure(fase.Error!);
        if (fase.Value != query.FaseId) return Result<ChamadaLocalizada>.Failure(ResultadoDaChamadaErrors.NaoEncontrado());
        return await localizacao.LocalizarAsync(query.ProcessoSeletivoId, query.FaseId, query.ChamadaId, query.ProdutoId,
            relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }

    /// <returns>O documento daquela chamada e daquele item; para qualquer outro, o resultado não encontrado.</returns>
    internal async Task<Result<DocumentoDoResultado>> ObterDocumentoAsync(
        ChamadaLocalizada chamada, ObterListaDaChamadaQuery query, CancellationToken cancellationToken)
    {
        DocumentoDoResultado? documento = await documentos.ObterDaChamadaAsync(query.ProcessoSeletivoId, query.ChamadaId,
            chamada.Item.Identidade.Chave, query.DocumentoId, cancellationToken).ConfigureAwait(false);
        return documento is null
            ? Result<DocumentoDoResultado>.Failure(ResultadoDaChamadaErrors.NaoEncontrado())
            : Result<DocumentoDoResultado>.Success(documento);
    }

    internal async Task<DocumentoDoResultadoDto> ProjetarAsync(
        ChamadaLocalizada chamada, DocumentoDoResultado documento, bool semEnvio, CancellationToken cancellationToken)
    {
        bool podeAbrir = await acessoArquivos.PodeAbrirAsync(chamada.Origem.Fase, chamada.Origem.ProcessoId, cancellationToken).ConfigureAwait(false);
        FormaDoNomePublico forma = LeituraDosDadosDoDocumento.FormaDoNome(chamada.Versao.Lida.Configuracao);
        TipoDeBanca[] tipos = LinhasDaListaDaChamada.Tipos(chamada, semEnvio);
        return await consulta.ProjetarAsync(documento, podeAbrir, chamada.Origem.Instante, forma,
            (arquivo, doNome) => TabelaDaListaDaChamada.Cabecalhos(arquivo.Formato, doNome, tipos), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<(ChamadaLocalizada Chamada, DocumentoDoResultado Documento)>> LocalizarComDocumentoAsync(
        ObterListaDaChamadaQuery query, CancellationToken cancellationToken)
    {
        Result<ChamadaLocalizada> chamada = await LocalizarAsync(query, cancellationToken).ConfigureAwait(false);
        if (chamada.IsFailure) return Result<(ChamadaLocalizada, DocumentoDoResultado)>.Failure(chamada.Error!);
        Result<DocumentoDoResultado> documento = await ObterDocumentoAsync(chamada.Value!, query, cancellationToken).ConfigureAwait(false);
        return documento.IsFailure
            ? Result<(ChamadaLocalizada, DocumentoDoResultado)>.Failure(documento.Error!)
            : Result<(ChamadaLocalizada, DocumentoDoResultado)>.Success((chamada.Value!, documento.Value!));
    }

    private async Task<Result<bool>> SemEnvioAsync(ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        Result<FormulariosDaChamada> envio = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada.Chamada), chamada.Origem.Versoes);
        if (envio.IsFailure) return Result<bool>.Failure(envio.Error!);
        IReadOnlySet<Guid>? semEnvio = await envios
            .SemEnvioAsync(chamada, envio.Value!, chamada.InscricoesConvocadas, cancellationToken).ConfigureAwait(false);
        return Result<bool>.Success(semEnvio is { Count: > 0 });
    }
}
