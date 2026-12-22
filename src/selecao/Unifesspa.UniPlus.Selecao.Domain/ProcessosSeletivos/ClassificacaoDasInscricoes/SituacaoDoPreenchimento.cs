namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>Até onde o cálculo preencheu as vagas do processo.</summary>
public enum SituacaoDoPreenchimento
{
    Concluido = 1,

    /// <summary>Em algum curso, pessoas empatadas sem critério que as separe disputam a última vaga.</summary>
    InterrompidoPorEmpate = 2,

    /// <summary>
    /// O processo não tem uma única opção de curso, e o cálculo ainda não preenche as vagas pela 2ª. Prevalece sobre o empate, que continua
    /// visível no curso.
    /// </summary>
    FaltaPreencherPelaSegundaOpcao = 3,
}
