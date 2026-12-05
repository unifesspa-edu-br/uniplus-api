namespace Unifesspa.UniPlus.Regras.Services;

using System.Collections.Frozen;

/// <summary>Dados derivados da oferta de vagas, sem configuração própria no processo.</summary>
public static class CalculadosPelaOfertaDeVagas
{
    /// <summary>Os códigos dos dados que a oferta deriva.</summary>
    public static IReadOnlySet<string> Dados { get; } = new[]
    {
        ModalidadeDoCandidato.Dado,
        OpcaoPelasCotasDaLei.Dado,
    }.ToFrozenSet(StringComparer.Ordinal);
}
