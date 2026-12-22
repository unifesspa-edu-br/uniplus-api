namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;

public static class JulgamentoDeRecursoErrors
{
    public static DomainError SentidoInvalido() => new(JulgamentoDeRecursoErrorCodes.SentidoInvalido, "Informe um voto favorável ou desfavorável.");
    public static DomainError ImpedidoDeJulgar() => new(JulgamentoDeRecursoErrorCodes.ImpedidoDeJulgar, "A banca ou a pessoa está impedida de julgar este recurso.");
    public static DomainError PrazoEmCurso() => new(JulgamentoDeRecursoErrorCodes.PrazoEmCurso, "O julgamento só começa depois do fim do prazo de recurso.");
    public static DomainError DesignacaoIncompleta(int faltam) => new(JulgamentoDeRecursoErrorCodes.DesignacaoIncompleta,
        faltam == 1 ? "Falta 1 titular designado para a banca julgar." : $"Faltam {faltam} titulares designados para a banca julgar.");
    public static DomainError SemLugarNaVotacao() => new(JulgamentoDeRecursoErrorCodes.SemLugarNaVotacao, "Você não ocupa, neste momento, um lugar com voto nesta banca.");
    public static DomainError SemEncaminhamento() => new(JulgamentoDeRecursoErrorCodes.SemEncaminhamento, "O recurso ainda não foi encaminhado a uma banca.");
    public static DomainError VotoSemProposta() => new(JulgamentoDeRecursoErrorCodes.VotoSemProposta, "Ainda não há proposta para votar neste julgamento.");
    public static DomainError PropostaMudou() => new(JulgamentoDeRecursoErrorCodes.PropostaMudou, "A proposta informada não é mais a atual. Consulte o julgamento e repita a operação.");
    public static DomainError VotacaoEncerrada() => new(JulgamentoDeRecursoErrorCodes.VotacaoEncerrada, "A votação desta proposta já foi encerrada.");
    public static DomainError LugarJaVotou() => new(JulgamentoDeRecursoErrorCodes.LugarJaVotou, "O voto deste lugar na banca já foi registrado por outra pessoa.");
    public static DomainError VotoRepetido() => new(JulgamentoDeRecursoErrorCodes.VotoRepetido, "O voto informado é igual ao já registrado.");
    public static DomainError QuorumNaoAtingido(int faltam) => new(JulgamentoDeRecursoErrorCodes.QuorumNaoAtingido,
        faltam == 1 ? "Falta 1 voto para atingir o quórum." : $"Faltam {faltam} votos para atingir o quórum.");
    public static DomainError VotacaoSemMaioria() => new(JulgamentoDeRecursoErrorCodes.VotacaoSemMaioria,
        "Houve empate, ou nenhum sentido alcançou a maioria exigida, e a decisão não foi gravada. Os votos continuam registrados; para decidir, a banca precisa votar de novo.");
    public static DomainError PresidenteSemVoto() => new(JulgamentoDeRecursoErrorCodes.PresidenteSemVoto, "Os votos não formaram maioria. A presidência precisa votar antes de encerrar.");
}
