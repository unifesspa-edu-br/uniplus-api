namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

public static class VotacaoDaBancaErrorCodes
{
    public const string DesignacaoIncompleta = "uniplus.selecao.banca.designacao_incompleta";
    public const string VotosInsuficientesParaEncerrar = "uniplus.selecao.banca.votos_insuficientes_para_encerrar";
    public const string NumeroEncerrado = "uniplus.selecao.votacao.numero_encerrado";
    public const string SemLugar = "uniplus.selecao.votacao.sem_lugar";
    public const string LugarJaVotou = "uniplus.selecao.votacao.lugar_ja_votou";
    public const string SentidoInvalido = "uniplus.selecao.votacao.sentido_invalido";
    public const string VotoRepetido = "uniplus.selecao.votacao.voto_repetido";
    public const string FaltamVotos = "uniplus.selecao.votacao.faltam_votos";
    public const string EmCurso = "uniplus.selecao.votacao.em_curso";
}
