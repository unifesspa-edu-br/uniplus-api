namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Mappings;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// Acha um documento do resultado gerado de um cálculo pelo item do edital, diz em que pé está a geração e separa um arquivo dele para ser
/// aberto.
/// </summary>
/// <remarks>
/// Não autoriza. O documento que não existe, o de outro item e o de outra origem recebem a mesma recusa do processo que não existe.
/// </remarks>
public sealed class ConsultaDoDocumentoDoResultado(ConfiguracaoVigenteDoProcesso configuracoes, IDocumentosDoResultadoRepository documentos,
    IDocumentoAPublicarRepository gravados, AcessoAosArquivosDoResultado acesso, TimeProvider relogio,
    DisponibilidadeDosArquivosDoResultado disponibilidade, ILeitorDosCalculosDaClassificacao calculos)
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
        Result<FormaDoNomePublico?> forma = await FormaDoNomeAsync(documento, instante, cancellationToken).ConfigureAwait(false);
        if (forma.IsFailure) return Result<DocumentoDoResultadoDto>.Failure(forma.Error!);
        return Result<DocumentoDoResultadoDto>.Success(await ProjetarAsync(documento, podeAbrir, instante, forma.Value,
            static (arquivo, doNome) => TabelasDoResultado.Cabecalhos(arquivo.Anexo, arquivo.Formato, doNome), cancellationToken).ConfigureAwait(false));
    }

    internal async Task<DocumentoDoResultadoDto> ProjetarAsync(
        DocumentoDoResultado documento, bool podeAbrir, DateTimeOffset instante, FormaDoNomePublico? forma,
        Func<ArquivoDoResultado, FormaDoNomePublico, IReadOnlyList<ColunaDoArquivoDoResultado>> cabecalhos, CancellationToken cancellationToken)
    {
        FormaDoNomePublico? doNome = documento.VersaoDoModelo == documento.Origem.VersaoAtualDoModelo ? forma : null;
        IReadOnlyList<ArquivoDoDocumentoDoResultadoDto> arquivos = await ArquivosAsync(documento, instante, doNome, cabecalhos, cancellationToken)
            .ConfigureAwait(false);
        return NaResposta(documento, arquivos, podeAbrir, instante);
    }

    // O documento substituído guarda os arquivos, que já não valem.
    private async Task<IReadOnlyList<ArquivoDoDocumentoDoResultadoDto>> ArquivosAsync(
        DocumentoDoResultado documento, DateTimeOffset instante, FormaDoNomePublico? forma,
        Func<ArquivoDoResultado, FormaDoNomePublico, IReadOnlyList<ColunaDoArquivoDoResultado>> cabecalhos, CancellationToken cancellationToken)
    {
        if (documento.SituacaoEm(instante) != SituacaoDoDocumentoDoResultado.Pronto) return [];
        Guid[] ids = [.. documento.Arquivos.Select(static arquivo => arquivo.DocumentoAPublicarId)];
        IReadOnlyList<DocumentoAPublicar> dosArquivos = await gravados
            .ListarDoProcessoAsync(documento.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DocumentoAPublicar> assinados = await gravados
            .ListarAssinadosDosArquivosAsync(documento.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        IReadOnlySet<Guid> usados = await disponibilidade.DocumentosUsadosAsync(documento.ProcessoSeletivoId, assinados, cancellationToken).ConfigureAwait(false);
        if (usados.Count > 0) assinados = [.. assinados.Where(assinado => usados.Contains(assinado.Id))];
        return [.. documento.Arquivos.Join(dosArquivos, static arquivo => arquivo.DocumentoAPublicarId, static gravado => gravado.Id,
            (arquivo, gravado) => NaResposta(arquivo, gravado, assinados, forma, cabecalhos))];
    }

    private async Task<Result<FormaDoNomePublico?>> FormaDoNomeAsync(
        DocumentoDoResultado documento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (documento.SituacaoEm(instante) != SituacaoDoDocumentoDoResultado.Pronto || documento.VersaoDoModelo != documento.Origem.VersaoAtualDoModelo)
            return Result<FormaDoNomePublico?>.Success(null);
        Guid calculoId = documento.CalculoId ?? throw new InvalidOperationException("O documento não tem cálculo.");
        Guid versaoId = await calculos.ObterVersaoDaConfiguracaoAsync(documento.ProcessoSeletivoId, documento.ItemDoEdital, calculoId, cancellationToken)
            .ConfigureAwait(false) ?? throw new InvalidOperationException("O cálculo do documento não foi encontrado.");
        Result<ConfiguracaoVigente> versao = await configuracoes.LerDaVersaoAsync(documento.ProcessoSeletivoId, versaoId, cancellationToken).ConfigureAwait(false);
        return versao.IsFailure ? Result<FormaDoNomePublico?>.Failure(versao.Error!)
            : Result<FormaDoNomePublico?>.Success(LeituraDosDadosDoDocumento.FormaDoNome(versao.Value!.Configuracao));
    }

    /// <returns>O arquivo e o registro dele no armazenamento, ou a recusa quando o documento não está pronto ou não tem o arquivo.</returns>
    internal async Task<Result<(ArquivoDoResultado Arquivo, DocumentoAPublicar Gravado)>> ObterArquivoAsync(
        ObterAcessoAoArquivoDoResultadoQuery query, CancellationToken cancellationToken)
    {
        Result<DocumentoDoResultado> lido = await DoItemAsync(
            query.ProcessoSeletivoId, query.Item, query.DocumentoId, cancellationToken).ConfigureAwait(false);
        return lido.IsFailure
            ? Result<(ArquivoDoResultado, DocumentoAPublicar)>.Failure(lido.Error!)
            : await ObterArquivoAsync(lido.Value!, query.ArquivoId, cancellationToken).ConfigureAwait(false);
    }

    /// <returns>O arquivo do documento e o registro dele no armazenamento, ou a recusa quando o documento não está pronto, o arquivo não é dele ou foi apagado.</returns>
    internal async Task<Result<(ArquivoDoResultado Arquivo, DocumentoAPublicar Gravado)>> ObterArquivoAsync(
        DocumentoDoResultado documento, Guid arquivoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        if (documento.Situacao != SituacaoDoDocumentoDoResultado.Pronto)
            return Result<(ArquivoDoResultado, DocumentoAPublicar)>.Failure(NaoGerado);
        if (documento.Arquivos.SingleOrDefault(arquivo => arquivo.Id == arquivoId) is not { } arquivo)
            return Result<(ArquivoDoResultado, DocumentoAPublicar)>.Failure(AcessoAoProcesso.NaoEncontrado());
        DomainError? recusa = await disponibilidade.RecusaAsync(documento, arquivo, null, cancellationToken).ConfigureAwait(false);
        if (recusa is not null) return Result<(ArquivoDoResultado, DocumentoAPublicar)>.Failure(recusa);
        IReadOnlyList<DocumentoAPublicar> gravado = await gravados.ListarDoProcessoAsync(
            documento.ProcessoSeletivoId, [arquivo.DocumentoAPublicarId], cancellationToken).ConfigureAwait(false);
        return Result<(ArquivoDoResultado, DocumentoAPublicar)>.Success((arquivo, gravado.Single()));
    }

    /// <returns>O documento do cálculo daquele item, ou a mesma recusa do processo que não existe.</returns>
    internal async Task<Result<DocumentoDoResultado>> DoItemAsync(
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

    private static ArquivoDoDocumentoDoResultadoDto NaResposta(
        ArquivoDoResultado arquivo, DocumentoAPublicar gravado, IReadOnlyList<DocumentoAPublicar> assinados, FormaDoNomePublico? forma,
        Func<ArquivoDoResultado, FormaDoNomePublico, IReadOnlyList<ColunaDoArquivoDoResultado>> cabecalhos)
    {
        DocumentoAPublicar[] envios = arquivo.Formato == FormatoDeDocumento.Pdf
            ? [.. assinados.Where(a => a.ArquivoGeradoId == gravado.Id)] : [];
        DocumentoAPublicar? ultimo = envios.FirstOrDefault();
        DocumentoAPublicar? confirmado = ArquivosAssinadosDoResultado.UltimoConfirmado(arquivo, envios);
        return new(
            arquivo.Id, gravado.NomeArquivo, CodigoComRotulo<AnexoDoResultado>.De(arquivo.Anexo),
            CodigoComRotulo<FormatoDeDocumento>.De(arquivo.Formato), arquivo.Parte, arquivo.TotalDePartes,
            gravado.TamanhoBytes ?? throw new InvalidOperationException("O arquivo gerado não tem tamanho."),
            ultimo is null ? null : DocumentoAPublicarMapping.ToAssinadoDoResultadoDto(ultimo),
            confirmado?.ConfirmadoEm is { } data ? new(confirmado.Id, data) : null,
            Colunas(arquivo, forma, cabecalhos));
    }

    private static IReadOnlyList<ColunaDoDocumentoDoResultadoDto>? Colunas(
        ArquivoDoResultado arquivo, FormaDoNomePublico? forma,
        Func<ArquivoDoResultado, FormaDoNomePublico, IReadOnlyList<ColunaDoArquivoDoResultado>> cabecalhos) =>
        forma is null ? null
            : [.. cabecalhos(arquivo, forma).Select(static coluna => new ColunaDoDocumentoDoResultadoDto(coluna.Cabecalho, coluna.IdentificaPessoa))];
}
