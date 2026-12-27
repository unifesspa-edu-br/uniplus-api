namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Uma decisão contra a qual o recurso é apresentado, com as bancas que podem julgá-lo: as dedicadas à 1ª instância, agrupadas por
/// nível, a que decide primeiro na frente, e as que avaliaram o item recorrido.
/// </summary>
/// <param name="EtapaQueDecidiu">A etapa que tomou a decisão; ausente quando a decisão é da fase.</param>
internal sealed record DecisaoRecorrida(
    EtapaJulgada? EtapaQueDecidiu,
    IReadOnlyList<QuemJulgaORecurso.BancasDoNivel> DedicadasDaPrimeiraInstancia,
    IReadOnlyList<BancaDeclarada> Avaliadoras)
{
    /// <summary>O primeiro nível que tem banca; os seguintes não entram.</summary>
    internal QuemJulgaORecurso.Nivel Nivel =>
        PrimeiroNivelComDedicada?.Nivel
        ?? (Avaliadoras.Count > 0 ? QuemJulgaORecurso.Nivel.BancasQueAvaliaramOItem : QuemJulgaORecurso.Nivel.Ninguem);

    /// <summary>As bancas que julgam o recurso: as dedicadas do primeiro nível que tem banca ou, sem elas, as que avaliaram o item.</summary>
    internal IReadOnlyList<BancaDeclarada> Julgadoras => PrimeiroNivelComDedicada?.Bancas ?? Avaliadoras;

    private QuemJulgaORecurso.BancasDoNivel? PrimeiroNivelComDedicada =>
        DedicadasDaPrimeiraInstancia.FirstOrDefault(static nivel => nivel.Bancas.Count > 0);
}
