namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Results;

public static class JulgamentoDeRecursoErrors
{
    public static DomainError PropostaNaoAceitaNota() => new(JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota, "Esta proposta só aceita correções na classificação.");
    public static DomainError NotaDeEdicaoNaoIndicada() => new(JulgamentoDeRecursoErrorCodes.NotaDeEdicaoNaoIndicada, "Informe uma edição do ENEM indicada na inscrição.");
    public static DomainError NotaDeAreaInvalida() => new(JulgamentoDeRecursoErrorCodes.NotaDeAreaInvalida, "Informe uma das cinco áreas do ENEM.");
    public static DomainError NotaInvalida() => new(JulgamentoDeRecursoErrorCodes.NotaInvalida, $"Informe um valor de 0 a {EscalaDaNotaDoEnem.Maxima}, com até quatro casas decimais.");
    public static DomainError NotaComSituacaoInvalida() => new(JulgamentoDeRecursoErrorCodes.NotaComSituacaoInvalida, "Informe se a pessoa compareceu à prova.");
    public static DomainError NotaDeProvaAusente() => new(JulgamentoDeRecursoErrorCodes.NotaDeProvaAusente, "O valor de uma prova sem comparecimento deve ser zero.");
    public static DomainError NotaRepetida() => new(JulgamentoDeRecursoErrorCodes.NotaRepetida, "Esta área e edição já foram informadas.");
    public static DomainError AvaliacaoSemCincoAreas() => new(JulgamentoDeRecursoErrorCodes.AvaliacaoSemCincoAreas, "Para uma edição sem avaliação anterior, informe as cinco áreas do ENEM.");
    public static DomainError LinhasEliminadasNoCurso() => new(JulgamentoDeRecursoErrorCodes.LinhasEliminadasNoCurso, "Todas as linhas desta edição foram eliminadas no curso.");
    public static DomainError JaEncaminhado() => new(JulgamentoDeRecursoErrorCodes.JaEncaminhado, "Este recurso já tem banca.");
    public static DomainError AnaliseManual() => new(JulgamentoDeRecursoErrorCodes.AnaliseManual, "Nesta análise, a unidade indica a banca do recurso.");
    public static DomainError SemBancaApta() => new(JulgamentoDeRecursoErrorCodes.SemBancaApta, "Nenhuma banca pode julgar este recurso agora. Ele continua recebido.");
    public static DomainError DestinoNaoDefinido() => new(JulgamentoDeRecursoErrorCodes.DestinoNaoDefinido, "Este recurso ainda não tem banca definida. Ele continua recebido.");
    public static DomainError AnaliseAutomatica() => new(JulgamentoDeRecursoErrorCodes.AnaliseAutomatica, "Nesta análise, o sistema escolhe a banca, e há banca para este recurso. Encaminhe-o.");
    public static DomainError BancaNaoApta() => new(JulgamentoDeRecursoErrorCodes.BancaNaoApta, "A banca indicada não pode julgar este recurso.");
    public static DomainError BancaEncerrada() => new(JulgamentoDeRecursoErrorCodes.BancaEncerrada, "A banca indicada foi encerrada.");
    public static DomainError JulgamentoNaoEncontrado() => new(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado, "Este julgamento não foi encontrado nesta banca.");
    public static DomainError DeliberacaoNaoSuportada() => new(JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada,
        "A regra de decisão desta banca ainda não pode ser aplicada pelo sistema.");
    public static DomainError BancaSemVotacao() => new(JulgamentoDeRecursoErrorCodes.BancaSemVotacao,
        "Nesta banca uma só pessoa decide o recurso: não há voto a dar nem votação a encerrar. Registre a decisão.");
    public static DomainError PrazoEmCurso() => new(JulgamentoDeRecursoErrorCodes.PrazoEmCurso, "O julgamento só começa depois do fim do prazo de recurso.");
    public static DomainError ReexamePendente() => new(JulgamentoDeRecursoErrorCodes.ReexamePendente,
        "Há documento anexado de novo no recurso que ainda não foi reexaminado. O julgamento só começa depois do reexame.");
    public static DomainError VotoSemProposta() => new(JulgamentoDeRecursoErrorCodes.VotoSemProposta, "Ainda não há proposta para votar neste julgamento.");
    public static DomainError PropostaMudou() => new(JulgamentoDeRecursoErrorCodes.PropostaMudou, "A proposta informada não é mais a atual. Consulte o julgamento e repita a operação.");
    public static DomainError VotacaoEncerrada() => new(JulgamentoDeRecursoErrorCodes.VotacaoEncerrada, "A votação desta proposta já foi encerrada.");
    public static DomainError VotacaoSemMaioria() => new(JulgamentoDeRecursoErrorCodes.VotacaoSemMaioria,
        "Os votos não alcançaram a maioria ou a unanimidade que o edital exige, e a votação não foi encerrada. Os votos continuam registrados. "
        + "Para decidir, quem já votou pode mudar o voto, ou a banca pode registrar nova proposta e votar de novo.");
    public static DomainError JulgamentoConcluido() => new(JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, "Este julgamento já tem decisão.");
    public static DomainError VotacaoEmCurso() => new(JulgamentoDeRecursoErrorCodes.VotacaoEmCurso, "A decisão só pode ser registrada depois do encerramento da votação.");
    public static DomainError DeferimentoSemMelhora() => new(JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora,
        "O recurso seria deferido, mas a proposta registrada não melhora o resultado. A decisão não foi gravada. "
        + "Para dar razão ao recurso, devolva a proposta e registre outra, com a correção que melhora o resultado; se essa correção não puder "
        + "ser informada na proposta, deixe o julgamento aberto. Para indeferir: na banca que vota, devolva a proposta, registre outra e vote "
        + "de novo; na banca em que uma só pessoa decide, escolha um motivo desfavorável.");
    public static DomainError MotivoNaoInformado() => new(JulgamentoDeRecursoErrorCodes.MotivoNaoInformado, "Informe o motivo da decisão.");
    public static DomainError MotivoNaoAceito() => new(JulgamentoDeRecursoErrorCodes.MotivoNaoAceito, "O motivo não está na lista do edital para esta decisão.");
    public static DomainError MotivoDeFaltaDeEnvioIndisponivel() => new(JulgamentoDeRecursoErrorCodes.MotivoDeFaltaDeEnvioIndisponivel,
        "O edital desta chamada não traz um único motivo de falta de envio; o recurso não pode ser negado.");
    public static DomainError SentidoDivergeDoMotivo() => new(JulgamentoDeRecursoErrorCodes.SentidoDivergeDoMotivo,
        "O sentido informado não corresponde ao motivo escolhido.");
    public static DomainError MotivoIncoerente() => new(JulgamentoDeRecursoErrorCodes.MotivoIncoerente, "O motivo não corresponde ao resultado da votação.");
    public static DomainError JustificativaInvalida() => new(JulgamentoDeRecursoErrorCodes.JustificativaInvalida,
        "A justificativa é obrigatória e deve ter no máximo 2.000 caracteres.");
    public static DomainError NaoEstaComVoce() => new(JulgamentoDeRecursoErrorCodes.NaoEstaComVoce,
        "O recurso não está com você. Assuma o recurso, se a banca permitir, ou peça a atribuição à presidência.");
    public static DomainError NaoPermiteAssumir() => new(JulgamentoDeRecursoErrorCodes.NaoPermiteAssumir,
        "Este recurso só pode ser recebido por atribuição. Peça à presidência da banca.");
    public static DomainError JaAtribuido() => new(JulgamentoDeRecursoErrorCodes.JaAtribuido,
        "Este recurso já está com uma pessoa da banca. Consulte o julgamento.");
    public static DomainError RedesignacaoNaoPermitida() => new(JulgamentoDeRecursoErrorCodes.RedesignacaoNaoPermitida,
        "A redesignação deste recurso não é permitida.");
    public static DomainError ExigeOutroAvaliador() => new(JulgamentoDeRecursoErrorCodes.ExigeOutroAvaliador,
        "O edital exige que este recurso seja julgado por quem não avaliou a pessoa.");
    public static DomainError JaComAPessoaEscolhida() => new(JulgamentoDeRecursoErrorCodes.JaAtribuido,
        "Este recurso já está com a pessoa escolhida.");
    public static DomainError AtribuicaoMudou() => new(JulgamentoDeRecursoErrorCodes.AtribuicaoMudou,
        "A pessoa com quem o recurso está mudou. Consulte o julgamento e repita a operação.");
    public static DomainError BancaComVotacao() => new(JulgamentoDeRecursoErrorCodes.BancaComVotacao,
        "Nesta banca o recurso é decidido por votação e não é entregue a uma só pessoa: não há o que assumir nem atribuir.");
    public static DomainError FiltroDeSituacaoInvalido() => new(JulgamentoDeRecursoErrorCodes.FiltroDeSituacaoInvalido,
        "Situação inválida. Use um dos códigos publicados para a situação do julgamento.");
}
