namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>O que falta na versão publicada para ocupar as vagas.</summary>
public enum FaltaNaVersaoPublicada
{
    /// <summary>A ordem de ocupação e o quadro de remanejamento.</summary>
    PreenchimentoDasVagas = 1,

    /// <summary>A regra que diz quando a vaga sem candidato é remanejada.</summary>
    RegraDoMomentoDoRemanejamento = 2,
}
