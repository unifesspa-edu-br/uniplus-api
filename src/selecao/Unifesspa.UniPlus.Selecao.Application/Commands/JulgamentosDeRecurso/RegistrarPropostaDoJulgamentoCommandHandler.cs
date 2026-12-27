namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public static class RegistrarPropostaDoJulgamentoCommandHandler
{
    public static async Task<Result<ReciboDaPropostaDoJulgamentoDto>> Handle(
        RegistrarPropostaDoJulgamentoCommand command, JulgamentoSobTrava sobTrava, GravacaoDoJulgamento gravacao,
        LeituraDoContextoDasNotas leitura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(sobTrava);
        ArgumentNullException.ThrowIfNull(gravacao);
        ArgumentNullException.ThrowIfNull(leitura);
        Result<AtoNoJulgamento> obtido = await sobTrava
            .ObterParaConduzirAsync(command.Alvo, cancellationToken).ConfigureAwait(false);
        if (obtido.Value is not { } ato) { return Result<ReciboDaPropostaDoJulgamentoDto>.Failure(obtido.Error!); }

        return await RegistrarAsync(command, ato, leitura, gravacao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ReciboDaPropostaDoJulgamentoDto>> RegistrarAsync(RegistrarPropostaDoJulgamentoCommand command,
        AtoNoJulgamento ato, LeituraDoContextoDasNotas leitura, GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        Result<ContextoDasNotasDaProposta> contexto = ato.Julgamento.TipoDeDecisao == TipoMotivoDeDecisao.Classificacao && command.Notas is { Count: > 0 }
            ? await leitura.LerAsync(ato.Julgamento.ProcessoSeletivoId, ato.Julgamento.InscricaoId, ato.Atuacao.NaVotacao.Instante, cancellationToken).ConfigureAwait(false)
            : Result<ContextoDasNotasDaProposta>.Success(new([], []));
        if (contexto.IsFailure) { return Result<ReciboDaPropostaDoJulgamentoDto>.Failure(contexto.Error!); }
        Result<PropostaDoJulgamento> proposta = ato.Julgamento.Propor(ato.Atuacao, new(command.Notas ?? []), contexto.Value!);
        if (proposta.IsFailure) { return Result<ReciboDaPropostaDoJulgamentoDto>.ValidationFailure(proposta.Errors); }

        Result gravado = await gravacao.GravarAsync(ato.Julgamento, cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess
            ? Result<ReciboDaPropostaDoJulgamentoDto>.Success(new(proposta.Value!.Id, proposta.Value.ItemMelhora))
            : Result<ReciboDaPropostaDoJulgamentoDto>.Failure(gravado.Error!);
    }
}
