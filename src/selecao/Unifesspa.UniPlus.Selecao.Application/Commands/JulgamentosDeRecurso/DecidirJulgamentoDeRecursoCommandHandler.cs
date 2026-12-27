namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class DecidirJulgamentoDeRecursoCommandHandler
{
    public static async Task<Result<ReciboDaDecisaoDoRecursoDto>> Handle(DecidirJulgamentoDeRecursoCommand command,
        JulgamentoSobTrava sobTrava, MontagemDaAtuacaoNoJulgamento montagem, ICifradorDeTextoSensivel cifrador,
        GravacaoDoJulgamento gravacao, IOrigemDoResultadoContestado origem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(sobTrava);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(cifrador);
        ArgumentNullException.ThrowIfNull(gravacao);
        ArgumentNullException.ThrowIfNull(origem);
        Result<AtoNoJulgamento> obtido = await sobTrava.ObterParaConduzirAsync(command.Alvo, cancellationToken).ConfigureAwait(false);
        if (obtido.Value is not { } ato) { return Result<ReciboDaDecisaoDoRecursoDto>.Failure(obtido.Error!); }
        return await ConferirAsync(command.Pedido, ato, montagem, origem, cifrador, gravacao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ReciboDaDecisaoDoRecursoDto>> ConferirAsync(PedidoDeDecisao pedido, AtoNoJulgamento ato,
        MontagemDaAtuacaoNoJulgamento montagem, IOrigemDoResultadoContestado origem, ICifradorDeTextoSensivel cifrador,
        GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao = await montagem
            .ListarMotivosAsync(ato.Julgamento, ato.NumeroDaVersaoRegente, cancellationToken).ConfigureAwait(false);
        Result<bool> falta = await origem.ContestaFaltaDeEnvioAsync(ato.Julgamento, cancellationToken).ConfigureAwait(false);
        if (falta.IsFailure) { return Result<ReciboDaDecisaoDoRecursoDto>.Failure(falta.Error!); }
        MotivosDaDecisao motivos = new(daVersao, falta.Value);
        IReadOnlyList<FieldError> recusas = ato.Julgamento.ConferirDecisao(ato.Atuacao, pedido, motivos);
        return recusas.Count > 0
            ? Result<ReciboDaDecisaoDoRecursoDto>.ValidationFailure(recusas)
            : await DecidirAsync(pedido, ato, motivos, cifrador, gravacao, cancellationToken).ConfigureAwait(false);
    }

    // Só o pedido sem recusa chega aqui: nada se cifra para um pedido que não se grava.
    private static async Task<Result<ReciboDaDecisaoDoRecursoDto>> DecidirAsync(PedidoDeDecisao pedido, AtoNoJulgamento ato,
        MotivosDaDecisao motivos, ICifradorDeTextoSensivel cifrador, GravacaoDoJulgamento gravacao,
        CancellationToken cancellationToken)
    {
        TextoSensivelCifrado cifrada = await cifrador
            .CifrarAsync(JustificativaDoJulgamento.Texto(pedido.Justificativa!), cancellationToken).ConfigureAwait(false);
        Result<DecisaoDeRecurso> decisao = ato.Julgamento.Decidir(ato.Atuacao, pedido, motivos, cifrada);
        if (decisao.IsFailure) { return Result<ReciboDaDecisaoDoRecursoDto>.ValidationFailure(decisao.Errors); }

        Result gravado = await gravacao.GravarAsync(ato.Julgamento, cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess
            ? Result<ReciboDaDecisaoDoRecursoDto>.Success(new(decisao.Value!.Id))
            : Result<ReciboDaDecisaoDoRecursoDto>.Failure(gravado.Error!);
    }
}
