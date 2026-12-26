namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// Retira um arquivo do recurso enquanto o prazo está aberto. O que nunca constou de versão é apagado; o que consta continua guardado,
/// porque a versão enviada não muda.
/// </summary>
public sealed class RetiradaDoArquivoDoRecurso(
    LeituraDoArquivoDoRecurso leitura, IDocumentosDoRecurso doRecurso, IDocumentoDaInscricaoRepository documentos,
    IArquivosAApagarRepository arquivosAApagar, TimeProvider relogio)
{
    private static FieldError EmVerificacao { get; } = new(null, new DomainError(
        RecursoErrorCodes.DocumentoEmVerificacao,
        "Este arquivo já consta do recurso apresentado e ainda está em verificação. Aguarde o resultado para retirá-lo."));

    public async Task<Result> RetirarAsync(RetirarArquivoDoRecursoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Result<ArquivoLidoDoRecurso> lido = await leitura.ParaAlterarAsync(
            command.ProcessoSeletivoId, command.PrazoId, command.ArquivoId, "retirar documento do recurso", cancellationToken).ConfigureAwait(false);

        return lido.IsFailure ? Result.Failure(lido.Error!) : await ConferirERetirarAsync(lido.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirERetirarAsync(ArquivoLidoDoRecurso lido, CancellationToken cancellationToken)
    {
        // Quem perdeu a resposta repete o pedido, e o arquivo já está como ela queria.
        if (lido.Arquivo.Situacao == SituacaoDoArquivoDoCandidato.Retirado)
        {
            return Result.Success();
        }

        DateTimeOffset agora = relogio.GetUtcNow();
        IReadOnlyList<FieldError> recusas = Recusas(lido.Arquivo, lido.Situacao.Resultado.Prazo, agora);

        return recusas.Count > 0 ? Result.ValidationFailure(recusas) : await AplicarAsync(lido, agora, cancellationToken).ConfigureAwait(false);
    }

    // Retirar troca a situação do arquivo, e o resultado da verificação que ainda vai chegar se perderia. Com o prazo encerrado, não se
    // manda aguardar esse resultado: a retirada não será mais possível.
    internal static IReadOnlyList<FieldError> Recusas(ArquivoDaApresentacao arquivo, PrazoDeRecurso prazo, DateTimeOffset agora) =>
        RecusasDoRecursoApresentado.DoPrazo(prazo, agora) is { Count: > 0 } doPrazo
            ? doPrazo
            : arquivo is { JaFoiApresentado: true, Situacao: SituacaoDoArquivoDoCandidato.EmVerificacao } ? [EmVerificacao] : [];

    private async Task<Result> AplicarAsync(ArquivoLidoDoRecurso lido, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (lido.Arquivo.JaFoiApresentado)
        {
            Guardar(lido);
        }
        else
        {
            await documentos.RemoverArquivoAsync(lido.Arquivo, cancellationToken).ConfigureAwait(false);
            await AgendaDeLimpezaDoArquivoDoCandidato.AgendarAsync(arquivosAApagar, lido.Arquivo, agora, cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }

    private void Guardar(ArquivoLidoDoRecurso lido)
    {
        ApresentacaoDeDocumento documento = lido.DoRecurso.DocumentoDe(lido.Arquivo)
            ?? throw new InvalidOperationException($"O arquivo {lido.Arquivo.Id} do recurso não tem documento.");
        lido.Arquivo.Retirar(documento);
        if (!lido.DoRecurso.TemArquivo(documento))
        {
            doRecurso.RemoverDocumentoSemArquivo(documento);
        }
    }
}
