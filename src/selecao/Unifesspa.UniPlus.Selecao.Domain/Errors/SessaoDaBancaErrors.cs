namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As recusas da agenda das bancas, com o texto que a pessoa lê. Nenhuma cita local nem pessoa. As do momento da sessão e a da
/// sala também explicam, na agenda, por que uma ação não é permitida.
/// </summary>
public static class SessaoDaBancaErrors
{
    // O texto não diz o que a banca registrou: quem agenda não vê presença, falta, voto nem parecer.
    private const string ComQuemTratarARemarcacao = "Fale com a presidência ou a vice-presidência da banca.";

    public static DomainError NaoEncontrada() =>
        new(SessaoDaBancaErrorCodes.NaoEncontrada, "Sessão não encontrada nesta banca.");

    public static DomainError PrecondicaoRequerida() =>
        new(SessaoDaBancaErrorCodes.PrecondicaoRequerida, "Atualize a agenda e tente de novo.");

    public static DomainError PrecondicaoFalhou() =>
        new(SessaoDaBancaErrorCodes.PrecondicaoFalhou, "Outra pessoa mudou esta sessão. Atualize a agenda, confira a sessão e refaça a operação.");

    public static DomainError AlteradaPorOutraPessoa() =>
        new(SessaoDaBancaErrorCodes.AlteradaPorOutraPessoa, "Abra a lista de novo e confira as presenças antes de registrar.");

    public static DomainError EmAndamento() =>
        new(SessaoDaBancaErrorCodes.JaIniciada, "Esta sessão está em andamento. Altere a data, o horário ou o local antes do início ou depois do término.");

    public static DomainError JaComecouParaIncluir() =>
        new(SessaoDaBancaErrorCodes.JaIniciada, "Esta sessão já começou. Inclua as pessoas em uma sessão que ainda não começou.");

    public static DomainError InicioNaoFuturo() =>
        new(SessaoDaBancaErrorCodes.PeriodoInvalido, "Informe um início posterior ao momento atual.");

    public static DomainError TerminoNaoPosteriorAoInicio() =>
        new(SessaoDaBancaErrorCodes.PeriodoInvalido, "Informe um término posterior ao início.");

    public static DomainError FormaNaoDeclarada() =>
        new(SessaoDaBancaErrorCodes.FormaNaoDeclarada,
            "Esta banca não declara a forma da sessão na configuração publicada que rege a chamada. Sem ela, não é possível agendar.");

    public static DomainError LocalAusente() =>
        new(SessaoDaBancaErrorCodes.AcessoInvalido, "Informe o local da sessão presencial.");

    public static DomainError LocalInvalido() =>
        new(SessaoDaBancaErrorCodes.AcessoInvalido, $"Informe o local com até {SessaoAgendada.ComprimentoMaximoDoLocal} caracteres válidos.");

    public static DomainError LocalNaVideoconferencia() =>
        new(SessaoDaBancaErrorCodes.AcessoInvalido, "Esta sessão é por videoconferência. Não informe o local.");

    public static DomainError LinkNaSessaoPresencial() =>
        new(SessaoDaBancaErrorCodes.AcessoInvalido, "Esta sessão é presencial. Não informe link de sala.");

    public static DomainError LinkInvalido() =>
        new(SessaoDaBancaErrorCodes.AcessoInvalido,
            $"Informe um link que comece com https://, sem usuário nem senha no endereço, com até {LinkDaSala.TamanhoMaximoEmCaracteres} caracteres.");

    public static DomainError SalaAindaEmCriacao() =>
        new(SessaoDaBancaErrorCodes.SalaAindaEmCriacao,
            "Informe um link de reserva somente quando a sala não tiver sido criada ou a integração estiver desligada.");

    public static DomainError LinksDaMesmaSala() =>
        new(SessaoDaBancaErrorCodes.LinksDaMesmaSala,
            "O link da entrevista e o da discussão levam à mesma sala. Informe uma sala diferente para cada um.");

    public static DomainError ParticipanteForaDaChamada() =>
        new(SessaoDaBancaErrorCodes.ParticipanteForaDaChamada, "Informe uma convocação desta chamada que tenha sido encaminhada a esta banca.");

    public static DomainError AntesDoDiaPermitido(DateOnly primeiroDia) =>
        new(SessaoDaBancaErrorCodes.AntesDoDiaPermitido,
            $"A sessão só pode começar a partir de {primeiroDia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}, o dia seguinte ao fim do envio. Marque o início nesse dia ou depois.");

    public static DomainError BancaIncompletaNoHorario(int titulares, bool presidencia)
    {
        string faltaTitulares = titulares == 1 ? "falta 1 titular" : $"faltam {titulares} titulares";
        string falta = titulares == 0 ? "falta quem exerça a presidência" : faltaTitulares;
        if (titulares > 0 && presidencia) { falta += " e falta quem exerça a presidência"; }
        return new(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario,
            $"Nesse horário, a banca fica incompleta: {falta}. Complete a composição da banca ou escolha outro horário.");
    }

    public static DomainError RegistroAntesDoDiaPermitido(DateOnly primeiroDia) =>
        new(SessaoDaBancaErrorCodes.AntesDoDiaPermitido,
            $"Esta sessão ficou antes de {primeiroDia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}, o primeiro dia permitido, e precisa ser remarcada. Não se registra presença nem falta nova nela.");

    public static DomainError UmaPessoaPorVideoconferencia() =>
        new(SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas, "Na videoconferência, cada pessoa tem a própria sala. Marque uma sessão para cada pessoa.");

    public static DomainError SalaDeOutraPessoa() =>
        new(SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas, "Esta sala já é de outra pessoa. Marque uma sessão nova.");

    public static DomainError ConvocacaoRepetida() =>
        new(CodigosDeValidacao.Regra, "Esta convocação aparece mais de uma vez no pedido. Informe cada convocação uma só vez.");

    public static DomainError JaTemSessao() =>
        new(SessaoDaBancaErrorCodes.ParticipacaoMudou, "Esta convocação já tem sessão marcada. Atualize a agenda e informe a participação atual para trocá-la de sessão.");

    public static DomainError ParticipacaoCitadaNaoVigente() =>
        new(SessaoDaBancaErrorCodes.ParticipacaoMudou, "A participação informada não é a atual desta convocação. Atualize a agenda e repita o pedido.");

    public static DomainError JaEstaNaSessao() =>
        new(SessaoDaBancaErrorCodes.ParticipanteIndisponivel, "Esta convocação já está nesta sessão. Retire-a do pedido.");

    public static DomainError SessaoDeOrigemEmAndamento() =>
        new(SessaoDaBancaErrorCodes.ParticipanteIndisponivel, "A sessão em que a pessoa está marcada está em andamento. Passe-a para outra sessão depois do término.");

    public static DomainError SemAlteracao() =>
        new(SessaoDaBancaErrorCodes.SemAlteracao, "A sessão já está como informado. Altere ao menos um dado.");

    public static DomainError RemarcacaoDaPessoaImpedida() =>
        new(SessaoDaBancaErrorCodes.RemarcacaoImpedida,
            $"Esta pessoa não pode ser remarcada por causa do que a banca já registrou sobre ela. {ComQuemTratarARemarcacao}");

    public static DomainError RemarcacaoDaSessaoImpedida() =>
        new(SessaoDaBancaErrorCodes.RemarcacaoImpedida,
            $"Há pessoa nesta sessão que não pode ser remarcada por causa do que a banca já registrou sobre ela. {ComQuemTratarARemarcacao}");

    public static DomainError MotivoDaRemarcacaoAusente() =>
        new(SessaoDaBancaErrorCodes.MotivoDaRemarcacaoInvalido,
            "Informe o motivo da remarcação: a banca já registrou algo sobre uma das pessoas.");

    public static DomainError MotivoDaRemarcacaoIndevido() =>
        new(SessaoDaBancaErrorCodes.MotivoDaRemarcacaoInvalido,
            "O motivo da remarcação não cabe neste pedido. Envie o pedido sem ele.");

    public static DomainError ResultadoPublicado() =>
        new(AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado, "O resultado já foi publicado. A presença e a falta não podem mais ser registradas nem corrigidas.");

    public static DomainError AindaNaoComecou() =>
        new(SessaoDaBancaErrorCodes.AindaNaoComecou, "Esta sessão ainda não começou. Registre a presença ou a falta a partir do início dela.");

    public static DomainError FaltaAntesDaTolerancia() =>
        new(SessaoDaBancaErrorCodes.FaltaAntesDaTolerancia,
            "A tolerância de atraso da pessoa candidata ainda não terminou. Registre a falta depois dela, contada do início da sessão.");

    public static DomainError ParticipacaoRepetida() =>
        new(CodigosDeValidacao.Regra, "Esta pessoa aparece mais de uma vez no pedido. Informe cada pessoa uma só vez.");

    public static DomainError PessoaForaDaSessao() =>
        new(SessaoDaBancaErrorCodes.ParticipacaoMudou, "Esta pessoa não está mais nesta sessão. Atualize a agenda e refaça o registro.");

    public static DomainError FaltaSemMotivo() =>
        new(SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido, "Informe o motivo da falta.");

    public static DomainError MotivoForaDoEdital() =>
        new(SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido, "O edital desta chamada não prevê este motivo para a falta. Escolha um dos motivos apresentados.");

    public static DomainError MotivoNaPresenca() =>
        new(SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido, "O motivo só é informado na falta. Retire-o do registro de presença.");

    public static DomainError PresencaSemAlteracao() =>
        new(SessaoDaBancaErrorCodes.PresencaSemAlteracao, "O registro desta pessoa já está como informado. Retire-a do pedido ou mude o registro.");

    public static DomainError CorrecaoSemJustificativa() =>
        new(AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida, "Informe a justificativa para corrigir um registro já feito.");

    public static DomainError JustificativaSemCorrecao() =>
        new(AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida, "Nenhum registro deste pedido corrige outro. Retire a justificativa.");
}
