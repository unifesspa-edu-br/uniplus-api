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
    public static DomainError JulgamentoConcluido() => new(JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, "Este julgamento já tem decisão.");
    public static DomainError VotacaoEmCurso() => new(JulgamentoDeRecursoErrorCodes.VotacaoEmCurso, "A decisão só pode ser registrada depois do encerramento da votação.");
    public static DomainError DeferimentoSemMelhora() => new(JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora,
        "A votação foi favorável, mas a proposta não melhora o resultado. Devolva a proposta.");
    public static DomainError MotivoNaoInformado() => new(JulgamentoDeRecursoErrorCodes.MotivoNaoInformado, "Informe o motivo da decisão.");
    public static DomainError MotivoNaoAceito() => new(JulgamentoDeRecursoErrorCodes.MotivoNaoAceito, "O motivo não está na lista do edital para esta decisão.");
    public static DomainError MotivoIncoerente() => new(JulgamentoDeRecursoErrorCodes.MotivoIncoerente, "O motivo não corresponde ao resultado da votação.");
    public static DomainError JustificativaInvalida() => new(JulgamentoDeRecursoErrorCodes.JustificativaInvalida,
        "A justificativa é obrigatória e deve ter no máximo 2.000 caracteres.");
    public static DomainError PropostaNaoAceitaNota() => new(JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota,
        "As notas só podem ser informadas no recurso contra a classificação.");
    public static DomainError NotaDeEdicaoNaoIndicada() => new(JulgamentoDeRecursoErrorCodes.NotaDeEdicaoNaoIndicada,
        "Informe uma edição do ENEM indicada na inscrição.");
    public static DomainError NotaDeAreaInvalida() => new(JulgamentoDeRecursoErrorCodes.NotaDeAreaInvalida, "Informe uma das cinco áreas do ENEM.");
    public static DomainError NotaInvalida() => new(JulgamentoDeRecursoErrorCodes.NotaInvalida,
        "Informe uma nota de 0 a 1000, com no máximo 3 casas decimais.");
    public static DomainError NotaComSituacaoInvalida() => new(JulgamentoDeRecursoErrorCodes.NotaComSituacaoInvalida,
        "Informe se a pessoa fez a prova ou faltou.");
    public static DomainError NotaDeProvaAusente() => new(JulgamentoDeRecursoErrorCodes.NotaDeProvaAusente, "A nota de prova com falta deve ser zero.");
    public static DomainError NotaRepetida() => new(JulgamentoDeRecursoErrorCodes.NotaRepetida, "A nota desta área e edição já foi informada.");
}
