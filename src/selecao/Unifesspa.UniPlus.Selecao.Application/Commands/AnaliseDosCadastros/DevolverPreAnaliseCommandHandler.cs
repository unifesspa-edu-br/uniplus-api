namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Confere que a pré-análise é da convocação do cadastro de quem conduz e a devolve.</summary>
public static class DevolverPreAnaliseCommandHandler
{
    public static async Task<Result<PreAnaliseDevolvidaDto>> Handle(DevolverPreAnaliseCommand command,
        PreAnalisesDoConvocado preAnalises, DevolucaoDaPreAnalise devolucao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preAnalises);
        ArgumentNullException.ThrowIfNull(devolucao);
        Result<IReadOnlyList<PreAnaliseDoConvocadoEncontrada>> daConvocacao = await preAnalises.ListarAsync(
            command.AtoAutorizado, command.ProcessoSeletivoId, command.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        if (daConvocacao.IsFailure)
        {
            return Result<PreAnaliseDevolvidaDto>.ValidationFailure(daConvocacao.Errors);
        }

        // A pré-análise de outra convocação ou de banca não ligada à de análise responde como a que não existe.
        return daConvocacao.Value!.SingleOrDefault(lida => lida.Cadastro.Avaliacao.Id == command.PreAnaliseId) is { } preAnalise
            ? await devolucao.DevolverAsync(command, preAnalise, cancellationToken).ConfigureAwait(false)
            : Result<PreAnaliseDevolvidaDto>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
    }
}
