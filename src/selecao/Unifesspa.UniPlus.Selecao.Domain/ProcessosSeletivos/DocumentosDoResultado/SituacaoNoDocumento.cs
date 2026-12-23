namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>A situação de uma pessoa num curso, como o documento do resultado a informa.</summary>
public enum SituacaoNoDocumento
{
    ClassificadaEmVaga = 1,

    /// <summary>Não tem vaga e espera uma no curso; o Anexo II traz a colocação.</summary>
    EmListaDeEspera = 2,

    /// <summary>Não tem vaga neste curso nem espera por ela, porque ocupa vaga em outro.</summary>
    ClassificadaEmOutroCurso = 3,

    NaoClassificada = 4,

    Eliminada = 5,
}
