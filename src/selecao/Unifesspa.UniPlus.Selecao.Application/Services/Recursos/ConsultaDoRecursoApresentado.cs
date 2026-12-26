namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O que há para a pessoa num prazo: a inscrição, o resultado e o recurso, nulo enquanto ela não recorreu.</summary>
public sealed record SituacaoNoPrazo(Inscricao Inscricao, ResultadoRecorrivel Resultado, RecursoApresentado? Apresentado);

/// <summary>O recurso que a pessoa apresentou, com a inscrição e o resultado dele.</summary>
public sealed record RecursoLido(Inscricao Inscricao, ResultadoRecorrivel Resultado, RecursoApresentado Recurso);

/// <summary>Lê o que há para o dono da inscrição num prazo de recurso.</summary>
public sealed class ConsultaDoRecursoApresentado(
    InscricaoDoDono inscricaoDoDono, ITravaDaInscricao trava, LeituraDosResultadosRecorriveis resultados, IRecursosApresentados recursos)
{
    internal static DomainError NaoApresentado { get; } =
        new(RecursoErrorCodes.NaoApresentado, "Você ainda não apresentou recurso neste prazo.");

    /// <summary>O recurso apresentado; recusa quando a pessoa ainda não recorreu no prazo.</summary>
    public async Task<Result<RecursoLido>> ObterAsync(Guid processoSeletivoId, Guid prazoId, CancellationToken cancellationToken)
    {
        Result<SituacaoNoPrazo> situacao = await SituacaoAsync(processoSeletivoId, prazoId, "consultar o recurso", cancellationToken).ConfigureAwait(false);
        if (situacao.IsFailure)
        {
            return Result<RecursoLido>.Failure(situacao.Error!);
        }

        return situacao.Value!.Apresentado is { } recurso
            ? Result<RecursoLido>.Success(new(situacao.Value.Inscricao, situacao.Value.Resultado, recurso))
            : Result<RecursoLido>.Failure(NaoApresentado);
    }

    /// <summary>A inscrição, o resultado e o recurso, se houver.</summary>
    public async Task<Result<SituacaoNoPrazo>> SituacaoAsync(Guid processoSeletivoId, Guid prazoId, string acao, CancellationToken cancellationToken)
    {
        Result<Inscricao> inscricao = await inscricaoDoDono.ObterAtivaAsync(processoSeletivoId, acao, cancellationToken).ConfigureAwait(false);

        return await DaInscricaoAsync(inscricao, prazoId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// O mesmo que <see cref="SituacaoAsync"/>, para quem vai gravar: a inscrição fica travada até o fim da transação, depois do
    /// processo, e o recurso e os documentos dele não mudam no meio do pedido.
    /// </summary>
    public async Task<Result<SituacaoNoPrazo>> SituacaoTravadaAsync(Guid processoSeletivoId, Guid prazoId, string acao, CancellationToken cancellationToken)
    {
        Result<Inscricao> inscricao = await inscricaoDoDono
            .ObterAtivaTravadaAsync(processoSeletivoId, acao, trava, cancellationToken).ConfigureAwait(false);

        return await DaInscricaoAsync(inscricao, prazoId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<SituacaoNoPrazo>> DaInscricaoAsync(Result<Inscricao> lida, Guid prazoId, CancellationToken cancellationToken)
    {
        if (lida.IsFailure)
        {
            return Result<SituacaoNoPrazo>.Failure(lida.Error!);
        }

        Inscricao inscricao = lida.Value!;
        Result<ResultadoRecorrivel> resultado = await resultados
            .ObterAsync(inscricao.ProcessoSeletivoId, prazoId, cancellationToken).ConfigureAwait(false);

        return resultado.IsFailure
            ? Result<SituacaoNoPrazo>.Failure(resultado.Error!)
            : Result<SituacaoNoPrazo>.Success(new(
                inscricao, resultado.Value!, await recursos.ObterAsync(inscricao.Id, prazoId, cancellationToken).ConfigureAwait(false)));
    }
}
