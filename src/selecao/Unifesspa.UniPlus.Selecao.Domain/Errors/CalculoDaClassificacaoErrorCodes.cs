namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que impede calcular a classificação de um processo.</summary>
public static class CalculoDaClassificacaoErrorCodes
{
    public const string ItemSemDecisaoDeClassificacao = "uniplus.selecao.classificacao.item_sem_decisao_de_classificacao";
    public const string CalculoLocalNaoPrevisto = "uniplus.selecao.classificacao.calculo_local_nao_previsto";
    public const string RegraSemCalculo = "uniplus.selecao.classificacao.regra_sem_calculo";
    public const string HomologacaoDasInscricoesSemCalculo = "uniplus.selecao.classificacao.homologacao_das_inscricoes_sem_calculo";

    /// <summary>A consulta de pendências sem causa, ou com causa que não existe.</summary>
    public const string CausaDaPendenciaInvalida = "uniplus.selecao.classificacao.causa_da_pendencia_invalida";
}
