namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O conjunto fechado dos códigos de <see cref="AvisoConformidade.Codigo"/>. Um cliente liga a
/// apresentação do aviso ao código, nunca à mensagem.
/// </summary>
public static class CodigosDeAvisoDeConformidade
{
    /// <summary>
    /// O mesmo tipo de ato é declarado como definitivo em mais de uma fase ou etapa, isto é, fecha
    /// mais de um ciclo recursal por declarações distintas.
    /// </summary>
    public const string CronogramaTipoDefinitivoEmMaisDeUmLugar = "cronograma_tipo_definitivo_em_mais_de_um_lugar";

    /// <summary>
    /// Uma fase declara a regra de homologação das inscrições sem nenhuma condição: ela homologa toda
    /// inscrição enviada.
    /// </summary>
    public const string HomologacaoDasInscricoesSemCondicao = "homologacao_das_inscricoes_sem_condicao";

    /// <summary>
    /// Uma parte declara a eliminação do processo, mas o que ela pede só alcança algumas modalidades de uma oferta com
    /// ampla concorrência.
    /// </summary>
    public const string EliminacaoRestritaAModalidade = "eliminacao_restrita_a_modalidade";

    /// <summary>Uma parte declara a eliminação do processo, mas o que ela pede só vale para quem pediu o acréscimo.</summary>
    public const string EliminacaoRestritaAoAcrescimo = "eliminacao_restrita_ao_acrescimo";

    /// <summary>
    /// Um documento obrigatório, pedido depois da inscrição, não declara a consequência para quem não o comprova, nem
    /// na exigência nem no grupo que decide por ele.
    /// </summary>
    public const string ExigenciaObrigatoriaSemConsequencia = "exigencia_obrigatoria_sem_consequencia";

    /// <summary>
    /// Duas exigências pedem o mesmo tipo de documento, a segunda poderia usar o arquivo enviado na primeira e não o
    /// declara: a pessoa envia o documento duas vezes.
    /// </summary>
    public const string ExigenciaDoMesmoTipoSemEnvioUnico = "exigencia_do_mesmo_tipo_sem_envio_unico";

    /// <summary>Um documento do formulário de recurso está marcado como obrigatório, o que não impede a pessoa de recorrer.</summary>
    public const string DocumentoObrigatorioNoRecurso = "documento_obrigatorio_no_recurso";

    /// <summary>Uma banca decide por uma só pessoa, sem votação, o recurso que lhe couber.</summary>
    public const string RecursoDecididoPorUmaPessoa = "cronograma_recurso_decidido_por_uma_pessoa";

    /// <summary>
    /// A retificação deixa uma fase que tinha assinantes na versão publicada sem nenhum. O aviso não impede o envio; ele
    /// avisa que, sem assinantes, os documentos da fase e das etapas dela não podem ser emitidos.
    /// </summary>
    public const string FaseFicaSemAssinantes = "fase_fica_sem_assinantes";
}
