namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Critério declarado para atribuir o recurso a uma pessoa avaliadora.</summary>
public enum CriterioDeAtribuicaoDoRecurso
{
    [CodigoDeContrato("QUEM_AVALIOU", "Quem avaliou", Descricao = "O recurso é atribuído a quem avaliou.")]
    QuemAvaliou = 1,

    [CodigoDeContrato("SOMENTE_OUTRO_AVALIADOR", "Somente outro avaliador", Descricao = "Quem avaliou não recebe o recurso.")]
    SomenteOutroAvaliador = 2,

    [CodigoDeContrato("SEM_PREFERENCIA", "Sem preferência", Descricao = "Não há preferência por quem avaliou.")]
    SemPreferencia = 3,
}
