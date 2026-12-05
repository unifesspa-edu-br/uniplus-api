namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Commands.DocumentosDaInscricao;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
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
    TimeProvider timeProvider, ICorrecaoPendenteRepository correcoes, PrazoDoFormularioResolver prazo)
{
    public async Task<Result<ArquivoDaApresentacao>> ConfirmarAsync(
        Inscricao inscricao, ArquivoDaApresentacao arquivo, ConfirmarEnvioDeDocumentoDaInscricaoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(arquivo);
        ArgumentNullException.ThrowIfNull(command);
        DateTimeOffset agora = timeProvider.GetUtcNow();
        if (!inscricao.EhRascunho && await ConferirPrazoAsync(inscricao, arquivo, agora, cancellationToken).ConfigureAwait(false) is { } recusaDoPrazo)
            return Result<ArquivoDaApresentacao>.Failure(recusaDoPrazo);
        return ConferirArquivo(arquivo, command.ETag, agora) is { } recusa
            ? Result<ArquivoDaApresentacao>.Failure(recusa)
            : await ReivindicarAsync(inscricao, arquivo, command.ETag, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<DomainError?> ConferirPrazoAsync(Inscricao inscricao, ArquivoDaApresentacao arquivo, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Guid? preenchimento = arquivo.ApresentacaoId is { } id
            ? (await documentos.ObterApresentacaoAsync(id, cancellationToken).ConfigureAwait(false))?.PreenchimentoId
            : await PreenchimentoDaCorrecaoAsync(inscricao.Id, arquivo, cancellationToken).ConfigureAwait(false);
        string? codigo = preenchimento is { } valor
            ? await documentos.ObterFormularioDoPreenchimentoAsync(valor, cancellationToken).ConfigureAwait(false) : null;
        return codigo is null ? AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado
            : await prazo.ConferirAsync(inscricao.ProcessoSeletivoId, CodigoDoFormulario.Criar(codigo).Value!, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Guid?> PreenchimentoDaCorrecaoAsync(Guid inscricaoId, ArquivoDaApresentacao arquivo, CancellationToken cancellationToken)
    {
        IReadOnlyList<ApresentacaoDaCorrecaoPendente> apresentacoes = await documentos.ListarDocumentosDaCorrecaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        Guid? correcaoId = apresentacoes.SingleOrDefault(d => d.Id == arquivo.ApresentacaoDaCorrecaoPendenteId)?.CorrecaoPendenteId;
        CorrecoesDaInscricao pendentes = await correcoes.ObterDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        return pendentes.Todas.SingleOrDefault(c => c.Id == correcaoId)?.PreenchimentoId;
    }

    private static DomainError? ConferirArquivo(ArquivoDaApresentacao arquivo, string etag, DateTimeOffset agora)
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

    private async Task<Result<ArquivoDaApresentacao>> ReivindicarAsync(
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
        ArquivoDaApresentacao arquivo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        ArquivosDaInscricao daInscricao = await enviados.CarregarParaOCandidatoAsync(arquivo.InscricaoId, cancellationToken).ConfigureAwait(false);
        return (Result<ArquivoDaApresentacaoDto>.Success(daInscricao.ParaOCandidato().Single(a => a.ArquivoId == arquivo.Id)), [PedidoDeVerificacao.De(arquivo)]);
    }
}
