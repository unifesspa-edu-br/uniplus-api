namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos do parecer da banca sobre a inscrição na homologação.</summary>
public static class ParecerDaInscricaoErrorCodes
{
    public const string MotivoNaoInformado = "uniplus.selecao.parecer_da_inscricao.motivo_nao_informado";
    public const string MotivoNaoAceito = "uniplus.selecao.parecer_da_inscricao.motivo_nao_aceito";
    public const string MotivoComSentidoIncompativel = "uniplus.selecao.parecer_da_inscricao.motivo_com_sentido_incompativel";
    public const string ResultadoJaPublicado = "uniplus.selecao.parecer_da_inscricao.resultado_ja_publicado";
    public const string SemInscricoes = "uniplus.selecao.parecer_da_inscricao.sem_inscricoes";
    public const string LoteAcimaDoLimite = "uniplus.selecao.parecer_da_inscricao.lote_acima_do_limite";
    public const string InscricoesRepetidas = "uniplus.selecao.parecer_da_inscricao.inscricoes_repetidas";
    public const string IndeferimentoEmLote = "uniplus.selecao.parecer_da_inscricao.indeferimento_em_lote";
    public const string TextoInvalido = "uniplus.selecao.parecer_da_inscricao.texto_invalido";
    public const string FaseAnteriorNaoConcluida = "uniplus.selecao.parecer_da_inscricao.fase_anterior_nao_concluida";
    public const string DeferimentoSemSugestao = "uniplus.selecao.parecer_da_inscricao.deferimento_sem_sugestao";
    public const string ParecerRepetido = "uniplus.selecao.parecer_da_inscricao.parecer_repetido";
    public const string InscricaoNaoDisponivel = "uniplus.selecao.parecer_da_inscricao.inscricao_nao_disponivel";
    public const string ResultadoDaDecisaoInvalido = "uniplus.selecao.parecer_da_inscricao.resultado_invalido";
    public const string TextoNaoAdmitidoNoDeferimento = "uniplus.selecao.parecer_da_inscricao.texto_nao_admitido_no_deferimento";
}
