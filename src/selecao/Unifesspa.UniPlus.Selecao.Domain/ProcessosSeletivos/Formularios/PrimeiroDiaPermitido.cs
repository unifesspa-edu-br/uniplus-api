namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O primeiro dia em que a banca pode se reunir: o dia seguinte ao fim do envio, no fuso institucional (UNI-REQ-0550).</summary>
public sealed record PrimeiroDiaPermitido
{
    private readonly TimeZoneInfo _fuso;

    private PrimeiroDiaPermitido(DateOnly dia, TimeZoneInfo fuso) => (Dia, _fuso) = (dia, fuso);

    public DateOnly Dia { get; }
    public DateTimeOffset Inicio => DiaCivilNoFuso.MeiaNoite(Dia, _fuso);

    public static PrimeiroDiaPermitido DepoisDoEnvio(DateTimeOffset fimDoEnvio, TimeZoneInfo fusoInstitucional)
    {
        ArgumentNullException.ThrowIfNull(fusoInstitucional);
        return new(fusoInstitucional.DiaCivilDe(fimDoEnvio).AddDays(1), fusoInstitucional);
    }

    public bool Admite(DateTimeOffset inicioDaSessao) => _fuso.DiaCivilDe(inicioDaSessao) >= Dia;
}
