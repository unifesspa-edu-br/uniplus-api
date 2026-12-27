namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>Códigos de erro do recurso apresentado pela pessoa candidata.</summary>
public static class RecursoErrorCodes
{
    public const string PrazoNaoEncontrado = "uniplus.selecao.recurso.prazo_nao_encontrado";
    public const string NaoApresentado = "uniplus.selecao.recurso.nao_apresentado";
    public const string VersaoNaoEncontrada = "uniplus.selecao.recurso.versao_nao_encontrada";
    public const string JaApresentado = "uniplus.selecao.recurso.ja_apresentado";
    public const string ConflitoDeConcorrencia = "uniplus.selecao.recurso.conflito_de_concorrencia";
    public const string DocumentoEmVerificacao = "uniplus.selecao.recurso.documento_em_verificacao";
    public const string PrecondicaoRequerida = "uniplus.selecao.recurso.precondicao_requerida";
    public const string PrecondicaoFalhou = "uniplus.selecao.recurso.precondicao_falhou";
    public const string DocumentoNaoAceitoNaoAnexado = "uniplus.selecao.recurso.documento_indeferido_nao_anexado";
    public const string ForaDoPrazo = "uniplus.selecao.recurso.fora_do_prazo";
    public const string ResultadoAindaNaoDisponivel = "uniplus.selecao.recurso.resultado_ainda_nao_disponivel";
    public const string NaoParticipouDoResultado = "uniplus.selecao.recurso.nao_participou_do_resultado";
    public const string ResultadoNaoDesfavoravel = "uniplus.selecao.recurso.resultado_nao_desfavoravel";
    public const string SemDecisaoContestada = "uniplus.selecao.recurso.sem_decisao_contestada";
    public const string DecisaoRepetida = "uniplus.selecao.recurso.decisao_repetida";
    public const string DecisaoNaoContestavel = "uniplus.selecao.recurso.decisao_nao_contestavel";
    public const string DecisaoRetirada = "uniplus.selecao.recurso.decisao_retirada";
    public const string SemJustificativa = "uniplus.selecao.recurso.sem_justificativa";
}
