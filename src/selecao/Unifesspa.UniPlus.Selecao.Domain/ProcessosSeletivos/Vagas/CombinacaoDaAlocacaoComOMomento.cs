namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz se a regra de ordem de alocação e a regra do momento do remanejamento valem juntas: as duas dizem quando a vaga sem
/// candidato passa a outra modalidade e quando ela é oferecida à 2ª opção, e não podem se contradizer.
/// </summary>
public static class CombinacaoDaAlocacaoComOMomento
{
    // Cada par é escrito aqui com as versões: a regra nova só vale depois de alguém conferir com qual momento ela combina.
    private static readonly FrozenSet<((string Codigo, string Versao) Alocacao, (string Codigo, string Versao) Momento)> Aceitas = new[]
    {
        ((RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
            (RegraDoMomentoDoRemanejamento.NaHora.Codigo(), VersoesDasRegrasDoCatalogo.Primeira)),
        ((RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), VersoesDasRegrasDoCatalogo.Segunda),
            (RegraDoMomentoDoRemanejamento.DepoisDaSegundaOpcao.Codigo(), VersoesDasRegrasDoCatalogo.Primeira)),
    }.ToFrozenSet();

    public static bool Aceita(ReferenciaRegra alocacao, ReferenciaRegra momento)
    {
        ArgumentNullException.ThrowIfNull(alocacao);
        ArgumentNullException.ThrowIfNull(momento);
        return Aceitas.Contains(((alocacao.Codigo, alocacao.Versao), (momento.Codigo, momento.Versao)));
    }
}
