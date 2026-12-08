namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Unidades;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;

/// <summary>Confere e grava o cadastro da unidade.</summary>
public static class CriarUnidadeCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarUnidadeCommand command,
        ConferenciaDoCadastroDaUnidade conferencia,
        GravacaoDaUnidade gravacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(conferencia);
        ArgumentNullException.ThrowIfNull(gravacao);

        Result<Unidade> conferida = await conferencia.ConferirNovaAsync(command, cancellationToken).ConfigureAwait(false);
        return conferida.IsFailure
            ? Result<Guid>.ValidationFailure(conferida.Errors)
            : await gravacao.GravarNovaAsync(conferida.Value!, cancellationToken).ConfigureAwait(false);
    }
}
