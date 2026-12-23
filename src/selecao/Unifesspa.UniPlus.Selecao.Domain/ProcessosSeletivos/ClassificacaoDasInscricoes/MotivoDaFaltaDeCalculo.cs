namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>Por que não há cálculo para uma regra que o processo declara.</summary>
public enum MotivoDaFaltaDeCalculo
{
    /// <summary>A regra, naquela versão, não tem cálculo.</summary>
    RegraDesconhecida = 1,

    /// <summary>A nota final não vem só do ENEM: o processo não se baseia nele ou não tem uma única etapa com nota, a do ENEM.</summary>
    NotaNaoVemSoDoEnem = 2,

    /// <summary>A nota final é publicada numa escala diferente da do ENEM, e nenhuma regra diz como convertê-la.</summary>
    EscalaDaNotaFinal = 3,

    /// <summary>O acréscimo declara um teto, e nenhuma regra diz como aplicá-lo.</summary>
    TetoDoAcrescimo = 4,

    /// <summary>A regra depende de um resultado de etapa que o cálculo não recebe.</summary>
    ResultadoDaEtapaIndisponivel = 5,

    /// <summary>A regra compara a nota da etapa do ENEM, e nenhuma regra diz se é a nota com ou sem o acréscimo.</summary>
    NotaDaEtapaComAcrescimo = 6,

    /// <summary>A regra do momento do remanejamento contradiz a ordem de alocação.</summary>
    MomentoNaoCombina = 7,
}
