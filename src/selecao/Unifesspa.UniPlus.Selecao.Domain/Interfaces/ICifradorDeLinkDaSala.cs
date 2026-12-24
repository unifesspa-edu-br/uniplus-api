namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A cifra individual do link de uma sala de videoconferência.</summary>
public interface ICifradorDeLinkDaSala
{
    Task<LinkDaSalaCifrado> CifrarAsync(LinkDaSala link, CancellationToken cancellationToken);
    Task<LinkDaSala> DecifrarAsync(LinkDaSalaCifrado cifrado, CancellationToken cancellationToken);
}
