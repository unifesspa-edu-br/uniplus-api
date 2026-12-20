namespace Unifesspa.UniPlus.Portal.Application.Certames;

using Origens;

public sealed record ProvaDeServiceLocationDoPortalCommand;

// Handler de prova descartável da conferência de service location.
public static class ProvaDeServiceLocationDoPortalCommandHandler
{
    public static Task Handle(ProvaDeServiceLocationDoPortalCommand comando, IContratoPublicoDoCertame contrato)
        => Task.CompletedTask;
}
