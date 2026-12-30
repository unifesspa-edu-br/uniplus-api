namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Domain.Events;

using Services.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Email;

/// <summary>Avisa por e-mail a pessoa convocada quando a sessão dela é definida.</summary>
public static class AvisarSessaoDoParticipanteHandler
{
    public static Task<IReadOnlyList<EntregarEmail>> Handle(
        SessaoDoParticipanteDefinidaEvent definida, AvisoDaSessaoDoParticipante aviso, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definida);
        ArgumentNullException.ThrowIfNull(aviso);
        return aviso.AvisarAsync(definida, cancellationToken);
    }
}
