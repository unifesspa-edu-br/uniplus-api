namespace Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Uma chamada publicada, sem pessoa: o que outro módulo precisa para saber que a fase começou.</summary>
/// <param name="ChamadaId">A chamada.</param>
/// <param name="Numero">O número da chamada na fase.</param>
/// <param name="FaseChave">A fase da chamada.</param>
/// <param name="VersaoConfiguracaoId">A versão do edital que a chamada segue.</param>
/// <param name="PublicadaEm">O instante da publicação.</param>
/// <param name="InicioDoEnvio">O início do período de envio.</param>
/// <param name="FimDoEnvio">O fim do período de envio que vale hoje, já com os adiamentos.</param>
/// <param name="Excluida">A chamada foi excluída: a fase dela começou, mas ela não tem convocados nem resultado.</param>
public sealed record ChamadaPublicadaView(
    Guid ChamadaId, int Numero, string FaseChave, Guid VersaoConfiguracaoId, DateTimeOffset PublicadaEm,
    DateTimeOffset InicioDoEnvio, DateTimeOffset FimDoEnvio, bool Excluida);
