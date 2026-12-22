namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public static class JulgamentoDeRecursoErrorCodes
{
    public const string SentidoInvalido = "uniplus.selecao.recurso.sentido_invalido";
    public const string ImpedidoDeJulgar = "uniplus.selecao.recurso.impedido_de_julgar";
    public const string PrazoEmCurso = "uniplus.selecao.recurso.prazo_em_curso";
    public const string DesignacaoIncompleta = "uniplus.selecao.banca.designacao_incompleta";
    public const string SemLugarNaVotacao = "uniplus.selecao.recurso.sem_lugar_na_votacao";
    public const string SemEncaminhamento = "uniplus.selecao.recurso.sem_encaminhamento";
    public const string VotoSemProposta = "uniplus.selecao.recurso.voto_sem_proposta";
    public const string PropostaMudou = "uniplus.selecao.recurso.proposta_mudou";
    public const string VotacaoEncerrada = "uniplus.selecao.recurso.votacao_encerrada";
    public const string LugarJaVotou = "uniplus.selecao.recurso.lugar_ja_votou";
    public const string VotoRepetido = "uniplus.selecao.recurso.voto_repetido";
    public const string QuorumNaoAtingido = "uniplus.selecao.recurso.quorum_nao_atingido";
    public const string VotacaoSemMaioria = "uniplus.selecao.recurso.votacao_sem_maioria";
    public const string PresidenteSemVoto = "uniplus.selecao.banca.presidente_sem_voto";
}
