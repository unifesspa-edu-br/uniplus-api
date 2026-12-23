namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;

public static class JulgamentoDeRecursoErrors
{
    public static DomainError JulgamentoNaoEncontrado() => new(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado, "Este julgamento não foi encontrado nesta banca.");
    public static DomainError DeliberacaoNaoSuportada() => new(JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada,
        "A regra de decisão desta banca ainda não pode ser aplicada pelo sistema.");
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
    public static DomainError JulgamentoConcluido() => new(JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, "Este julgamento já tem decisão.");
    public static DomainError VotacaoEmCurso() => new(JulgamentoDeRecursoErrorCodes.VotacaoEmCurso, "A decisão só pode ser registrada depois do encerramento da votação.");
    public static DomainError DeferimentoSemMelhora() => new(JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora,
        "A votação foi favorável, mas o sistema ainda não registra a melhora do resultado. A decisão não foi gravada: o recurso continua "
        + "aberto e a votação continua registrada. Para dar razão ao recurso, deixe o julgamento aberto: quando o sistema "
        + "passar a aceitar a correção, devolva a proposta, registre outra, com a correção, e vote de novo. "
        + "Se a banca mudou de entendimento e quer indeferir, "
        + "devolva a proposta, registre outra e vote de novo.");
    public static DomainError MotivoNaoInformado() => new(JulgamentoDeRecursoErrorCodes.MotivoNaoInformado, "Informe o motivo da decisão.");
    public static DomainError MotivoNaoAceito() => new(JulgamentoDeRecursoErrorCodes.MotivoNaoAceito, "O motivo não está na lista do edital para esta decisão.");
    public static DomainError MotivoIncoerente() => new(JulgamentoDeRecursoErrorCodes.MotivoIncoerente, "O motivo não corresponde ao resultado da votação.");
    public static DomainError JustificativaInvalida() => new(JulgamentoDeRecursoErrorCodes.JustificativaInvalida,
        "A justificativa é obrigatória e deve ter no máximo 2.000 caracteres.");
}
