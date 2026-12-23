namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public static class RegistrarPropostaDoJulgamentoCommandHandler
{
    // A proposta ainda não leva correção de notas: só a matéria que decide a situação da pessoa melhora o resultado.
    public static async Task<Result<ReciboDaPropostaDoJulgamentoDto>> Handle(
        RegistrarPropostaDoJulgamentoCommand command, JulgamentoSobTrava sobTrava, GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(sobTrava);
        ArgumentNullException.ThrowIfNull(gravacao);
        Result<AtoNoJulgamento> obtido = await sobTrava
            .ObterAsync(command.Alvo, PermissaoSelecao.RecursosPresidirJulgamento, cancellationToken).ConfigureAwait(false);
        if (obtido.Value is not { } ato) { return Result<ReciboDaPropostaDoJulgamentoDto>.Failure(obtido.Error!); }

        Result<PropostaDoJulgamento> proposta = ato.Julgamento.Propor(ato.Atuacao, correcaoMelhora: false);
        if (proposta.IsFailure) { return Result<ReciboDaPropostaDoJulgamentoDto>.ValidationFailure(proposta.Errors); }

        Result gravado = await gravacao.GravarAsync(ato.Julgamento, cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess
            ? Result<ReciboDaPropostaDoJulgamentoDto>.Success(new(proposta.Value!.Id, proposta.Value.ItemMelhora))
            : Result<ReciboDaPropostaDoJulgamentoDto>.Failure(gravado.Error!);
    }
}
