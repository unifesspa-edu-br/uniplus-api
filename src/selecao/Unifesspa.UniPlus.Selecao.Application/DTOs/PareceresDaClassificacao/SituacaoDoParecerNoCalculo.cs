namespace Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Se o parecer de uma inscrição serve para o cálculo consultado.</summary>
public enum SituacaoDoParecerNoCalculo
{
    [CodigoDeContrato("VALE", "Vale para este cálculo")]
    Vale,

    [CodigoDeContrato("DEIXOU_DE_VALER", "Deixou de valer")]
    DeixouDeValer,
}

/// <summary>A regra única de quando uma inscrição ainda precisa de parecer, usada pela consulta da banca e pela publicação.</summary>
internal static class NecessidadeDeParecer
{
    /// <param name="parecer">Nulo quando a inscrição não tem parecer neste resultado.</param>
    internal static bool AindaPrecisaDeParecer(this SituacaoDoParecerNoCalculo? parecer) => parecer is not SituacaoDoParecerNoCalculo.Vale;
}

/// <summary>Por que um parecer dado antes deixou de valer.</summary>
public enum MotivoDeOParecerNaoValer
{
    [CodigoDeContrato("CALCULO_REFEITO", "A classificação foi calculada de novo depois do parecer")]
    CalculoRefeito,
}

/// <summary>Quais inscrições a consulta mostra, conforme o parecer.</summary>
public enum FiltroPelaSituacaoDoParecer
{
    /// <summary>As que ainda precisam de parecer: sem nenhum ou com um que deixou de valer.</summary>
    [CodigoDeContrato("PENDENTE", "Precisa de parecer")]
    Pendente,

    [CodigoDeContrato("SEM_PARECER", "Sem parecer")]
    SemParecer,

    [CodigoDeContrato("DEIXOU_DE_VALER", "Com parecer que deixou de valer")]
    DeixouDeValer,

    [CodigoDeContrato("VALE", "Com parecer que vale")]
    Vale,
}
