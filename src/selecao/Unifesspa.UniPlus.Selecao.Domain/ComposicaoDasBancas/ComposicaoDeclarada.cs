namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a configuração publicada declara sobre quem compõe a banca: os limites de titulares, o máximo de suplentes, se a
/// presidência é exigida e se a vice-presidência é admitida. O mínimo de integrantes que o quórum e os corretores pedem já
/// foi conferido na publicação sobre o limite inferior dos titulares, de modo que conferir esse limite basta.
/// </summary>
public sealed record ComposicaoDeclarada(int MinimoDeTitulares, int MaximoDeTitulares, int MaximoDeSuplentes,
    bool ExigePresidencia, bool AdmiteVice)
{
    /// <summary>Se os titulares informados atendem ao mínimo e, quando exigida, há presidência.</summary>
    internal bool Completa(int titulares, bool temPresidencia) =>
        OQueFalta(titulares, temPresidencia) is null;

    internal FaltaNaBanca? OQueFalta(int titulares, bool temPresidencia)
    {
        int faltamTitulares = Math.Max(0, MinimoDeTitulares - titulares);
        bool faltaPresidencia = ExigePresidencia && !temPresidencia;
        return faltamTitulares == 0 && !faltaPresidencia ? null : new(faltamTitulares, faltaPresidencia);
    }

    internal static ComposicaoDeclarada? De(PapelDaBanca papel, RegraDeDeliberacao? regra)
    {
        if (regra is null) { return null; }
        (int minimo, int maximo) = regra.FaixaDeIntegrantes is { } faixa ? (faixa.Minimo, faixa.Maximo) : (regra.Integrantes ?? 0, regra.Integrantes ?? 0);
        return new(minimo, maximo, regra.Suplentes, papel != PapelDaBanca.ConfereEPedeReenvio, regra.TemVicePresidente == true);
    }
}
