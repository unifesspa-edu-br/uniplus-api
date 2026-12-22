namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>A fase publicada e as ofertas de curso do processo na mesma versão.</summary>
/// <param name="Chave">Identifica a fase entre versões.</param>
/// <param name="OrganizadaEmChamadas">Se a fase publica chamadas.</param>
/// <param name="VersaoConfiguracaoId">A versão lida.</param>
/// <param name="Ofertas">As ofertas de curso da versão.</param>
public sealed record FaseNaVersaoVigente(
    ChaveLocal Chave,
    bool OrganizadaEmChamadas,
    Guid VersaoConfiguracaoId,
    IReadOnlyList<OfertaNaVersaoVigente> Ofertas);
