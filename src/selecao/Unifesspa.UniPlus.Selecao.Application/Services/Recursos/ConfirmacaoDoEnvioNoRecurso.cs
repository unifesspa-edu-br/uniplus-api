namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Põe em verificação o arquivo que a pessoa enviou no recurso, enquanto o prazo está aberto.</summary>
public sealed class ConfirmacaoDoEnvioNoRecurso(
    LeituraDoArquivoDoRecurso leitura, IDocumentoDaInscricaoRepository documentos,
    IOptions<ReconciliacaoDaVerificacaoOptions> reconciliacao, TimeProvider relogio)
{
    public async Task<Result<ArquivoLidoDoRecurso>> ConfirmarAsync(ConfirmarEnvioDeDocumentoDoRecursoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Result<ArquivoLidoDoRecurso> lido = await leitura.ParaAlterarAsync(
            command.ProcessoSeletivoId, command.PrazoId, command.ArquivoId, "confirmar o envio do documento no recurso", cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure)
        {
            return lido;
        }

        DateTimeOffset agora = relogio.GetUtcNow();
        IReadOnlyList<FieldError> recusas = Recusas(lido.Value!, command.ETag, agora);

        return recusas.Count > 0
            ? Result<ArquivoLidoDoRecurso>.ValidationFailure(recusas)
            : await ReivindicarAsync(lido.Value!, command.ETag, agora, cancellationToken).ConfigureAwait(false);
    }

    // Com o prazo encerrado, as outras recusas mandariam enviar o arquivo de novo, o que não é mais possível.
    private static IReadOnlyList<FieldError> Recusas(ArquivoLidoDoRecurso lido, string etag, DateTimeOffset agora) =>
        RecusasDoRecursoApresentado.DoPrazo(lido.Situacao.Resultado.Prazo, agora) is { Count: > 0 } doPrazo
            ? doPrazo
            : ConfirmacaoDoArquivoPendente.Recusa(lido.Arquivo, etag, agora) is { } recusa ? [new FieldError(null, recusa)] : [];

    private async Task<Result<ArquivoLidoDoRecurso>> ReivindicarAsync(
        ArquivoLidoDoRecurso lido, string etag, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        PoliticaDeRepublicacao politica = reconciliacao.Value.Politica;
        if (!await documentos.TentarReivindicarConfirmacaoAsync(
            lido.Arquivo.Id, etag, agora, agora + politica.PrazoApos(1), cancellationToken).ConfigureAwait(false))
        {
            return Result<ArquivoLidoDoRecurso>.Failure(ArquivoDaApresentacao.StatusInvalidoParaConfirmacao);
        }

        ConfirmacaoDoArquivoPendente.ConfirmarReivindicado(documentos, lido.Arquivo, etag, relogio, politica);
        return Result<ArquivoLidoDoRecurso>.Success(lido);
    }
}
