namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A quem o recurso é encaminhado na banca em que uma só pessoa decide; ausente equivale a sem preferência.</summary>
public enum CriterioDeAtribuicaoDoRecurso
{
    [CodigoDeContrato("PREFERIR_QUEM_AVALIOU", "Preferir quem avaliou", Descricao = "O recurso vai de preferência a quem avaliou; a presidência ou o vice pode designar outra pessoa, com justificativa.")]
    PreferirQuemAvaliou = 1,

    [CodigoDeContrato("SOMENTE_OUTRO_AVALIADOR", "Somente outro avaliador", Descricao = "Quem avaliou não recebe o recurso.")]
    SomenteOutroAvaliador = 2,

    [CodigoDeContrato("SEM_PREFERENCIA", "Sem preferência", Descricao = "Vale só a forma de atribuição.")]
    SemPreferencia = 3,
}
