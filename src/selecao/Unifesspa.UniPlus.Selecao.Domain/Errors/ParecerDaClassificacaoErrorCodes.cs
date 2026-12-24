namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos próprios do parecer da banca sobre a classificação; os que valem para qualquer parecer estão em <see cref="ParecerDaInscricaoErrorCodes"/>.</summary>
public static class ParecerDaClassificacaoErrorCodes
{
    public const string ItensDescumpridosInvalidos = "uniplus.selecao.classificacao.itens_descumpridos_invalidos";
    public const string ItensDescumpridosNaoAdmitidos = "uniplus.selecao.classificacao.itens_descumpridos_nao_admitidos";
    public const string CausasDiferentes = "uniplus.selecao.classificacao.causas_diferentes";
    public const string CalculoInformadoInvalido = "uniplus.selecao.classificacao.calculo_informado_invalido";
    public const string CalculoSubstituido = "uniplus.selecao.classificacao.calculo_substituido";
    public const string FiltroDeSentidoInvalido = "uniplus.selecao.classificacao.filtro_de_sentido_invalido";
    public const string FiltroDeSituacaoInvalido = "uniplus.selecao.classificacao.filtro_de_situacao_do_parecer_invalido";
}
