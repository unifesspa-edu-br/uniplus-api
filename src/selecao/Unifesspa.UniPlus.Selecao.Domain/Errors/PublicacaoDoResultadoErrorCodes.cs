namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que impede gerar o documento do resultado, abrir os arquivos dele ou publicar o resultado de um item do edital.</summary>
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

    /// <summary>O resultado do item já foi publicado neste ciclo.</summary>
    public const string ResultadoJaPublicado = "uniplus.selecao.documento_do_resultado.resultado_ja_publicado";

    /// <summary>O documento teria mais arquivos do que um ato aceita como anexos.</summary>
    public const string DocumentoComAnexosDemais = "uniplus.selecao.documento_do_resultado.documento_com_anexos_demais";

    /// <summary>O documento foi gerado de dados que não são mais os atuais, ou há outro mais recente.</summary>
    public const string DocumentoDesatualizado = "uniplus.selecao.documento_do_resultado.documento_desatualizado";

    /// <summary>
    /// O documento não foi pedido, ou a geração não terminou, falhou ou foi descartada. Na abertura de um arquivo, também o documento
    /// substituído, cujos arquivos já não valem.
    /// </summary>
    public const string DocumentoNaoGerado = "uniplus.selecao.documento_do_resultado.documento_nao_gerado";

    /// <summary>A publicação não recebe o documento do resultado: corrige um ato, ou o item não exige o cálculo.</summary>
    public const string ListaNaoSeAplica = "uniplus.selecao.documento_do_resultado.lista_nao_se_aplica";

    /// <summary>O pedido de publicação informa o documento do resultado e também quem assina o ato.</summary>
    public const string AssinanteDefinidoNaGeracao = "uniplus.selecao.documento_do_resultado.assinante_definido_na_geracao";

    /// <summary>O arquivo informado não identifica uma única parte em PDF do documento.</summary>
    public const string ArquivoInformadoInvalido = "uniplus.selecao.documento_do_resultado.arquivo_informado_invalido";

    /// <summary>O arquivo assinado informado não é o último confirmado da parte.</summary>
    public const string ArquivoAssinadoSubstituido = "uniplus.selecao.documento_do_resultado.arquivo_assinado_substituido";

    /// <summary>Faltam arquivos assinados de partes do documento.</summary>
    public const string SemArquivoAssinado = "uniplus.selecao.documento_do_resultado.sem_arquivo_assinado";

    /// <summary>O arquivo não está mais disponível para abertura.</summary>
    public const string ArquivoApagado = "uniplus.selecao.documento_do_resultado.arquivo_apagado";
}
