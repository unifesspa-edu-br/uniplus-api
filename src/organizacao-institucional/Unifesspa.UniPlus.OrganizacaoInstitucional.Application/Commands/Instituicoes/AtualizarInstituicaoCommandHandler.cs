namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Instituicoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;

/// <summary>Confere e grava a atualização do cadastro.</summary>
public static class AtualizarInstituicaoCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarInstituicaoCommand command,
        ConferenciaDoCadastroDaInstituicao conferencia,
        GravacaoDaInstituicao gravacao,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(conferencia);
        ArgumentNullException.ThrowIfNull(gravacao);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset agora = timeProvider.GetUtcNow();
        Result<Instituicao> conferida = await conferencia.ConferirAtualizacaoAsync(command, agora, cancellationToken).ConfigureAwait(false);
        return conferida.IsFailure
            ? Result.ValidationFailure(conferida.Errors)
            : await gravacao.GravarAtualizacaoAsync(conferida.Value!, command, agora, cancellationToken).ConfigureAwait(false);
    }
}
