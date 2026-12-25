namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que impede publicar o resultado de um item do edital a partir do cálculo da classificação.</summary>
public static class PublicacaoDoResultadoErrorCodes
{
    /// <summary>O item exige o cálculo, e nenhum foi registrado no ciclo atual dele.</summary>
    public const string CalculoAusente = "uniplus.selecao.classificacao.calculo_ausente";

    /// <summary>O último cálculo não corresponde mais ao edital, à forma de calcular ou aos dados atuais.</summary>
    public const string CalculoDesatualizado = "uniplus.selecao.classificacao.calculo_defasado";

    /// <summary>O cálculo parou num empate e não chegou ao fim: não se publica nem recebe parecer.</summary>
    public const string CalculoNaoChegouAoFim = "uniplus.selecao.classificacao.calculo_nao_chegou_ao_fim";

    /// <summary>Alguma inscrição do cálculo não tem parecer da banca que valha para ele.</summary>
    public const string InscricoesSemParecer = "uniplus.selecao.classificacao.inscricoes_sem_parecer";
}
