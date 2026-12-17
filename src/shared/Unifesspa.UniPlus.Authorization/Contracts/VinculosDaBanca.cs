namespace Unifesspa.UniPlus.Authorization.Contracts;

using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A banca a que um resource se refere e o lugar dela no processo: a fase em que ela atua e, quando o ato acontece
/// numa etapa, a etapa. É o que a verificação de designação confere; o processo e a inscrição continuam no
/// <see cref="ResourceContext"/>.
/// </summary>
/// <remarks>
/// O lugar da banca (fase e etapa) é conferido contra a configuração que o ato usa. Sem <see cref="VersaoConfiguracaoId"/>,
/// é a configuração em edição, a que a composição da banca monta. Com ela, é a versão publicada que rege o ato, mesmo
/// quando uma retificação já gravada, e ainda não vigente, mudou o lugar da banca na configuração em edição.
/// </remarks>
public sealed record VinculosDaBanca
{
    /// <summary>Fase do cronograma em que a banca atua.</summary>
    public Guid FaseId { get; }

    /// <summary>Banca à qual a pessoa precisa estar designada.</summary>
    public Guid BancaId { get; }

    /// <summary>Etapa em que o ato acontece; nula quando o ato é da banca da fase, sem etapa.</summary>
    public Guid? EtapaId { get; }

    /// <summary>
    /// Versão publicada da configuração em que o pertencimento da banca à fase e à etapa é conferido; nula quando o
    /// pertencimento vale na configuração em edição.
    /// </summary>
    public Guid? VersaoConfiguracaoId { get; }

    private VinculosDaBanca(Guid faseId, Guid bancaId, Guid? etapaId, Guid? versaoConfiguracaoId)
    {
        FaseId = faseId;
        BancaId = bancaId;
        EtapaId = etapaId;
        VersaoConfiguracaoId = versaoConfiguracaoId;
    }

    /// <summary>Monta os vínculos; rejeita identificador vazio, que nunca aponta para uma banca real.</summary>
    public static Result<VinculosDaBanca> From(
        Guid faseId, Guid bancaId, Guid? etapaId = null, Guid? versaoConfiguracaoId = null) =>
        faseId == Guid.Empty || bancaId == Guid.Empty || etapaId == Guid.Empty || versaoConfiguracaoId == Guid.Empty
            ? Result<VinculosDaBanca>.Failure(new DomainError(
                AuthorizationErrorCodes.VinculosDaBancaInvalidos,
                "Fase, banca, etapa e versão da configuração, quando informadas, precisam ser identificadores reais."))
            : Result<VinculosDaBanca>.Success(new VinculosDaBanca(faseId, bancaId, etapaId, versaoConfiguracaoId));
}
