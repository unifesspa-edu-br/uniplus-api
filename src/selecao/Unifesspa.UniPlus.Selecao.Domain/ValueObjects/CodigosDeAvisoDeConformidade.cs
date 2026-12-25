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

    /// <summary>Uma banca decide por uma só pessoa, sem votação, o recurso que lhe couber.</summary>
    public const string RecursoDecididoPorUmaPessoa = "cronograma_recurso_decidido_por_uma_pessoa";
}
