namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class DevolverPropostaDoJulgamentoCommandHandler
{
    public static async Task<Result<ReciboDaDevolucaoDaPropostaDto>> Handle(DevolverPropostaDoJulgamentoCommand command,
        JulgamentoSobTrava sobTrava, ICifradorDeTextoSensivel cifrador, GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(sobTrava);
        ArgumentNullException.ThrowIfNull(cifrador);
        ArgumentNullException.ThrowIfNull(gravacao);
        Result<AtoNoJulgamento> obtido = await sobTrava
            .ObterAsync(command.Alvo, PermissaoSelecao.RecursosPresidirJulgamento, cancellationToken).ConfigureAwait(false);
        if (obtido.Value is not { } ato) { return Result<ReciboDaDevolucaoDaPropostaDto>.Failure(obtido.Error!); }

        IReadOnlyList<FieldError> recusas = ato.Julgamento.ConferirDevolucao(ato.Atuacao, command.PropostaId, command.Justificativa);
        return recusas.Count > 0
            ? Result<ReciboDaDevolucaoDaPropostaDto>.ValidationFailure(recusas)
            : await DevolverAsync(command, ato, cifrador, gravacao, cancellationToken).ConfigureAwait(false);
    }

    // Só o pedido sem recusa chega aqui: nada se cifra para um pedido que não se grava.
    private static async Task<Result<ReciboDaDevolucaoDaPropostaDto>> DevolverAsync(DevolverPropostaDoJulgamentoCommand command,
        AtoNoJulgamento ato, ICifradorDeTextoSensivel cifrador, GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        TextoSensivelCifrado cifrada = await cifrador
            .CifrarAsync(JustificativaDoJulgamento.Texto(command.Justificativa!), cancellationToken).ConfigureAwait(false);
        Result<DevolucaoDaProposta> devolucao = ato.Julgamento.Devolver(ato.Atuacao, command.PropostaId, command.Justificativa, cifrada);
        if (devolucao.IsFailure) { return Result<ReciboDaDevolucaoDaPropostaDto>.ValidationFailure(devolucao.Errors); }

        Result gravado = await gravacao.GravarAsync(ato.Julgamento, cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess
            ? Result<ReciboDaDevolucaoDaPropostaDto>.Success(new(devolucao.Value!.Id))
            : Result<ReciboDaDevolucaoDaPropostaDto>.Failure(gravado.Error!);
    }
}
