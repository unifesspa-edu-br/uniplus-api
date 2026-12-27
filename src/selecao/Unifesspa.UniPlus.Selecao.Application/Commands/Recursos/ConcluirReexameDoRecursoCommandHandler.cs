namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

/// <summary>
/// Lê, confere e cifra antes de travar qualquer linha, porque isso decifra e consulta permissões; a conclusão trava, confere o estado
/// e grava.
/// </summary>
public static class ConcluirReexameDoRecursoCommandHandler
{
    public static async Task<Result<ReexameConcluidoDto>> Handle(ConcluirReexameDoRecursoCommand command,
        LeituraDoReexame leitura, PreparoDoReexame preparo, ConclusaoDoReexame conclusao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(preparo);
        ArgumentNullException.ThrowIfNull(conclusao);
        Result<ReexameLido> lido = await leitura.LerPendenteAsync(
            new(command.ProcessoSeletivoId, command.AtoAutorizado, command.RecursoId), cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure)
        {
            return Result<ReexameConcluidoDto>.Failure(lido.Error!);
        }

        Result<IReadOnlyList<ConclusaoPreparada>> preparado = await preparo
            .PrepararAsync(command, lido.Value!, cancellationToken).ConfigureAwait(false);
        return await conclusao.ConcluirAsync(command, lido.Value!, preparado, cancellationToken).ConfigureAwait(false);
    }
}
