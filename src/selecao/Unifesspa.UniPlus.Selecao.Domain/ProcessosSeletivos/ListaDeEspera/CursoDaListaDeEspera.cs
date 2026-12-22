namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O curso em cuja lista de espera a pessoa fica.</summary>
internal static class CursoDaListaDeEspera
{
    /// <returns>
    /// O curso indicado na inscrição ou, sem indicação, a única opção. Nulo quando há duas opções e nenhuma indicação: a instituição
    /// ainda não definiu em que lista a pessoa fica, e a definição entra aqui.
    /// </returns>
    internal static Guid? De(OpcoesDeCursoDaInscricao opcoes) =>
        opcoes.ListaDeEspera ?? (opcoes.Segunda is null ? opcoes.Primeira : null);
}
