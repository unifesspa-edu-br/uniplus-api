namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Commands.DocumentosDaInscricao;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

/// <summary>Prepara o arquivo para verificação, disputando a revisão da inscrição antes de confirmar o envio.</summary>
public sealed class ConfirmacaoDoEnvioDeDocumento(
    IInscricaoRepository inscricoes,
    IDocumentoDaInscricaoRepository documentos,
    DocumentosEnviadosDaInscricao enviados,
    IOptions<ReconciliacaoDaVerificacaoOptions> reconciliacao,
    TimeProvider timeProvider)
{
    public async Task<Result<ArquivoDaApresentacao>> ConfirmarAsync(
        Inscricao inscricao, ArquivoDaApresentacao arquivo, ConfirmarEnvioDeDocumentoDaInscricaoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(arquivo);
        ArgumentNullException.ThrowIfNull(command);
        DateTimeOffset agora = timeProvider.GetUtcNow();
        if (!inscricao.EhRascunho)
        {
            ArquivosDaInscricao arquivos = await enviados.CarregarParaOCandidatoAsync(inscricao, null, agora, cancellationToken).ConfigureAwait(false);
            if (arquivos.RecusaDoPrazoDe(arquivo) is { } recusaDoPrazo) return Result<ArquivoDaApresentacao>.Failure(recusaDoPrazo);
        }
        return ConferirArquivo(arquivo, command.ETag, agora) is { } recusa
            ? Result<ArquivoDaApresentacao>.Failure(recusa)
            : await ReivindicarAsync(inscricao, arquivo, command.ETag, agora, cancellationToken).ConfigureAwait(false);
    }

    internal static DomainError? ConferirArquivo(ArquivoDaApresentacao arquivo, string etag, DateTimeOffset agora)
    {
        Result etagValido = ArquivoDaApresentacao.ValidarETag(etag);
        if (etagValido.IsFailure)
        {
            return etagValido.Error;
        }
        if (arquivo.Situacao != SituacaoDoArquivoDoCandidato.Pendente)
        {
            return ArquivoDaApresentacao.StatusInvalidoParaConfirmacao;
        }
        return arquivo.ExpiraEm + RemocaoDeEnviosPendentesVencidos.Tolerancia <= agora ? ArquivoDaApresentacao.ObjetoNaoEncontrado : null;
    }

    internal async Task<Result<ArquivoDaApresentacao>> ReivindicarAsync(
        Inscricao inscricao, ArquivoDaApresentacao arquivo, string etag, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        PoliticaDeRepublicacao politica = reconciliacao.Value.Politica;
        if (!await documentos.TentarReivindicarConfirmacaoAsync(arquivo.Id, etag, agora, agora + politica.PrazoApos(1), cancellationToken).ConfigureAwait(false))
        {
            return Result<ArquivoDaApresentacao>.Failure(ArquivoDaApresentacao.StatusInvalidoParaConfirmacao);
        }
        if (!await inscricoes.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, apenasRascunho: false, cancellationToken).ConfigureAwait(false))
        {
            await documentos.DesfazerReivindicacaoAsync(arquivo.Id, cancellationToken).ConfigureAwait(false);
            return Result<ArquivoDaApresentacao>.Failure(AcessoAoDocumentoDaInscricao.InscricaoAlterada);
        }
        return ConfirmarReivindicado(arquivo, etag, politica);
    }

    private Result<ArquivoDaApresentacao> ConfirmarReivindicado(ArquivoDaApresentacao arquivo, string etag, PoliticaDeRepublicacao politica)
    {
        Result confirmacao = arquivo.Confirmar(etag, timeProvider, politica);
        if (confirmacao.IsFailure)
        {
            throw new InvalidOperationException(
                $"A confirmação do arquivo {arquivo.Id} falhou após a reivindicação atômica ({confirmacao.Error!.Code}); revertendo a transação.");
        }
        documentos.Atualizar(arquivo);
        return Result<ArquivoDaApresentacao>.Success(arquivo);
    }

    /// <summary>Relê os arquivos já confirmados para compor a resposta e o pedido de verificação no outbox.</summary>
    public async Task<(Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens)> ResponderAsync(
        Inscricao inscricao, ArquivoDaApresentacao arquivo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        ArquivosDaInscricao daInscricao = await enviados.CarregarParaOCandidatoAsync(inscricao, null, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return Responder(daInscricao, arquivo);
    }

    // A resposta da confirmação e o pedido de verificação, sobre os arquivos relidos por quem confirmou.
    internal static (Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens) Responder(
        ArquivosDaInscricao arquivos, ArquivoDaApresentacao arquivo) =>
        (Result<ArquivoDaApresentacaoDto>.Success(arquivos.ParaOCandidato().Single(a => a.ArquivoId == arquivo.Id)), [PedidoDeVerificacao.De(arquivo)]);
}
