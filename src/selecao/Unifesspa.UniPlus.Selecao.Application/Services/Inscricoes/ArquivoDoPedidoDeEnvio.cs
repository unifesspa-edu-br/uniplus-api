namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Domain.Entities;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

/// <summary>
/// As recusas do arquivo pedido, o arquivo pendente e a URL de envio, qualquer que seja o preenchimento que o recebe.
/// A recusa do prazo é de quem chama.
/// </summary>
public sealed class ArquivoDoPedidoDeEnvio(IArquivoDoCandidatoStorage storage, TimeProvider timeProvider, DocumentoDoArquivoNovo documentoNovo)
{
    // A busca é nula quando não há como conferir a exigência (não informada ou versão ilegível).
    internal static IReadOnlyList<FieldError> RecusasSemExigencia(PedidoParcial pedido, Result<ExigenciaDaInscricao.Localizada>? busca) =>
        [.. busca is null ? [] : new[] { new FieldError("exigenciaId", busca.Error!) },
            .. ArquivoDaApresentacao.RecusasDoTipoDeMidiaNuncaAceito(pedido.TipoDeMidia),
            .. ArquivoDaApresentacao.RecusasDoTamanhoSemExigencia(pedido.TamanhoBytes)];

    // As recusas independentes de uma exigência localizada, na ordem do pedido: ocorrência, apresentação, formato e tamanho.
    internal async Task<IReadOnlyList<FieldError>> RecusasDaExigenciaAsync(
        IPreenchimentoQueRecebeArquivo preenchimento, IPermissaoParaAlterarArquivos permissao,
        ExigenciaDaInscricao.Localizada localizada, PedidoParcial pedido, CancellationToken cancellationToken)
    {
        DomainError? ocorrencia = permissao.RecusaDaOcorrencia(localizada.Exigencia.FormularioCodigo.Valor, localizada.GrupoRepetido, pedido.OcorrenciaId);
        IReadOnlyList<FieldError> daApresentacao = await RecusasDaApresentacaoAsync(preenchimento, localizada, pedido, cancellationToken).ConfigureAwait(false);
        return [.. ocorrencia is null ? [] : new[] { new FieldError("ocorrenciaId", ocorrencia) }, .. daApresentacao,
            .. ArquivoDaApresentacao.RecusasDoArquivo(localizada.Exigencia, pedido.TipoDeMidia, pedido.TamanhoBytes)];
    }

    internal async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarAsync(
        IPreenchimentoQueRecebeArquivo preenchimento, PedidoDeEnvioCompleto pedido, ExigenciaDaInscricao.Localizada localizada,
        ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        Result<DocumentoDoArquivo> documento = await documentoNovo.ResolverDocumentoAsync(pedido, preenchimento, localizada, configuracao, cancellationToken).ConfigureAwait(false);
        if (documento.IsFailure) return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(documento.Error!);
        Result<ArquivoDaApresentacao> arquivo = ArquivoDaApresentacao.IniciarPendente(documento.Value!, preenchimento.Inscricao.Id, localizada.Exigencia,
            pedido.TipoDeMidia, pedido.TamanhoBytes, timeProvider, PrazosDoArquivoEnviado.Envio);
        return arquivo.IsFailure
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(arquivo.Errors)
            : await PrepararGravacaoAsync(arquivo.Value!, documento.Value!, preenchimento.Correcoes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<FieldError>> RecusasDaApresentacaoAsync(
        IPreenchimentoQueRecebeArquivo preenchimento, ExigenciaDaInscricao.Localizada localizada, PedidoParcial pedido, CancellationToken cancellationToken)
    {
        if (pedido is not { ExigenciaId: not null, ApresentacaoId: { } apresentacaoId })
        {
            return [];
        }

        Result conferida = await documentoNovo.ConferirPedidoAsync(preenchimento, localizada, pedido.OcorrenciaId, apresentacaoId, cancellationToken).ConfigureAwait(false);
        return conferida.IsFailure ? [new FieldError("apresentacaoId", conferida.Error!)] : [];
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> PrepararGravacaoAsync(
        ArquivoDaApresentacao arquivo, DocumentoDoArquivo documento, CorrecoesDaInscricao correcoes, CancellationToken cancellationToken)
    {
        string url = await storage.GerarUrlUploadAsync(arquivo.ObjectKey, arquivo.TipoDeMidia, PrazosDoArquivoEnviado.Envio, cancellationToken).ConfigureAwait(false);
        await documentoNovo.GravarArquivoAsync(arquivo, correcoes, cancellationToken).ConfigureAwait(false);
        return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Success(new IniciarEnvioDeDocumentoDaInscricaoDto(
            arquivo.Id, (documento.ApresentacaoId ?? documento.ApresentacaoDaCorrecaoId)!.Value, new Uri(url, UriKind.Absolute), arquivo.TipoDeMidia, arquivo.ExpiraEm));
    }

    // O que o pedido traz de cada campo, completo ou não: a conferência das recusas independentes é a mesma nos dois casos.
    internal sealed record PedidoParcial(Guid? ExigenciaId, string? OcorrenciaId, Guid? ApresentacaoId, string? TipoDeMidia, long? TamanhoBytes)
    {
        internal static PedidoParcial De(PedidoDeEnvioCompleto pedido) =>
            new(pedido.ExigenciaId, pedido.OcorrenciaId, pedido.ApresentacaoId, pedido.TipoDeMidia, pedido.TamanhoBytes);
    }
}
