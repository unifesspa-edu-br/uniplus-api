namespace Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Uma chamada publicada, sem número nem pessoa: o que outro módulo precisa para saber que a fase começou.</summary>
public sealed record ChamadaPublicadaView(string FaseChave, Guid VersaoConfiguracaoId, DateTimeOffset PublicadaEm);
