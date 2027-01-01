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
        Result<ChamadaLocalizada> chamada = await LocalizarAsync(query, cancellationToken).ConfigureAwait(false);
        return chamada.IsFailure
            ? Result<DocumentoDoResultadoDto>.Failure(chamada.Error!)
            : await ProjetarAsync(chamada.Value!, query.DocumentoId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ChamadaLocalizada>> LocalizarAsync(ObterListaDaChamadaQuery query, CancellationToken cancellationToken)
    {
        Result<Guid> fase = await acesso
            .ExigirAsync(query.ProcessoSeletivoId, query.ChamadaId, query.ProdutoId, cancellationToken).ConfigureAwait(false);
        if (fase.IsFailure) return Result<ChamadaLocalizada>.Failure(fase.Error!);
        if (fase.Value != query.FaseId) return Result<ChamadaLocalizada>.Failure(ResultadoDaChamadaErrors.NaoEncontrado());
        return await localizacao.LocalizarAsync(query.ProcessoSeletivoId, query.FaseId, query.ChamadaId, query.ProdutoId,
            relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DocumentoDoResultadoDto>> ProjetarAsync(
        ChamadaLocalizada chamada, Guid documentoId, CancellationToken cancellationToken)
    {
        Guid processo = chamada.Origem.ProcessoId;
        DocumentoDoResultado? documento = await documentos.ObterDaChamadaAsync(
            processo, chamada.Chamada.ChamadaId, chamada.Item.Identidade.Chave, documentoId, cancellationToken).ConfigureAwait(false);
        if (documento is null) return Result<DocumentoDoResultadoDto>.Failure(ResultadoDaChamadaErrors.NaoEncontrado());
        Result<bool> semEnvio = await SemEnvioAsync(chamada, cancellationToken).ConfigureAwait(false);
        return semEnvio.IsFailure
            ? Result<DocumentoDoResultadoDto>.Failure(semEnvio.Error!)
            : Result<DocumentoDoResultadoDto>.Success(await ProjetarAsync(chamada, documento, semEnvio.Value, cancellationToken).ConfigureAwait(false));
    }

    internal async Task<DocumentoDoResultadoDto> ProjetarAsync(
        ChamadaLocalizada chamada, DocumentoDoResultado documento, bool semEnvio, CancellationToken cancellationToken)
    {
        bool podeAbrir = await acessoArquivos.PodeAsync(chamada.Origem.Fase, chamada.Origem.ProcessoId, cancellationToken).ConfigureAwait(false);
        FormaDoNomePublico forma = LeituraDosDadosDoDocumento.FormaDoNome(chamada.Versao.Lida.Configuracao);
        TipoDeBanca[] tipos = LinhasDaListaDaChamada.Tipos(chamada, semEnvio);
        return await consulta.ProjetarAsync(documento, podeAbrir, chamada.Origem.Instante, forma,
            (arquivo, doNome) => TabelaDaListaDaChamada.Cabecalhos(arquivo.Formato, doNome, tipos), cancellationToken).ConfigureAwait(false);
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
