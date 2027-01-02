namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro da agenda das sessões das bancas.</summary>
public static class SessaoDaBancaErrorCodes
{
    /// <summary>A sessão não existe ou é de outra banca.</summary>
    public const string NaoEncontrada = "uniplus.selecao.sessao_da_banca.nao_encontrada";

    /// <summary>Quem altera a sessão não informou a versão que leu; responde 428.</summary>
    public const string PrecondicaoRequerida = "uniplus.selecao.sessao_da_banca.precondicao_requerida";

    /// <summary>A versão que quem altera leu não é mais a atual da sessão; responde 412.</summary>
    public const string PrecondicaoFalhou = "uniplus.selecao.sessao_da_banca.precondicao_falhou";

    /// <summary>A versão lida de uma das sessões não é mais a atual.</summary>
    public const string AlteradaPorOutraPessoa = "uniplus.selecao.sessao_da_banca.alterada_por_outra_pessoa";

    /// <summary>O momento da sessão não admite a operação: ela está em andamento ou já começou.</summary>
    public const string JaIniciada = "uniplus.selecao.sessao_da_banca.ja_iniciada";

    /// <summary>O início não é futuro ou o término não vem depois dele.</summary>
    public const string PeriodoInvalido = "uniplus.selecao.sessao_da_banca.periodo_invalido";

    /// <summary>A banca não declara a forma da sessão na versão da configuração da chamada.</summary>
    public const string FormaNaoDeclarada = "uniplus.selecao.sessao_da_banca.forma_nao_declarada";

    /// <summary>O local ou o link da sala falta, não é aceito ou não cabe na forma da sessão.</summary>
    public const string AcessoInvalido = "uniplus.selecao.sessao_da_banca.acesso_invalido";

    /// <summary>A convocação não é desta banca nesta chamada.</summary>
    public const string ParticipanteForaDaChamada = "uniplus.selecao.sessao_da_banca.participante_fora_da_chamada";

    /// <summary>A sessão começa antes do dia seguinte ao fim do envio.</summary>
    public const string AntesDoDiaPermitido = "uniplus.selecao.sessao_da_banca.antes_do_dia_permitido";

    /// <summary>A composição da banca fica incompleta durante a sessão.</summary>
    public const string BancaIncompletaNoHorario = "uniplus.selecao.sessao_da_banca.banca_incompleta_no_horario";

    /// <summary>A videoconferência tem, teve ou teria mais de uma pessoa.</summary>
    public const string VideoconferenciaComVariasPessoas = "uniplus.selecao.sessao_da_banca.videoconferencia_com_varias_pessoas";

    /// <summary>A participação citada no pedido não é a que vale para a convocação.</summary>
    public const string ParticipacaoMudou = "uniplus.selecao.sessao_da_banca.participacao_mudou";

    /// <summary>A pessoa não pode sair agora da sessão em que está, ou já está na sessão de destino.</summary>
    public const string ParticipanteIndisponivel = "uniplus.selecao.sessao_da_banca.participante_indisponivel";

    /// <summary>O pedido de alteração devolve a sessão como ela já está.</summary>
    public const string SemAlteracao = "uniplus.selecao.sessao_da_banca.sem_alteracao";

    /// <summary>O link da entrevista e o da discussão levam à mesma sala.</summary>
    public const string LinksDaMesmaSala = "uniplus.selecao.sessao_da_banca.links_da_mesma_sala";

    /// <summary>A sala ainda não admite link de reserva.</summary>
    public const string SalaAindaEmCriacao = "uniplus.selecao.sessao_da_banca.sala_ainda_em_criacao";

    /// <summary>A sessão ainda não começou, e não há presença nem falta a registrar.</summary>
    public const string AindaNaoComecou = "uniplus.selecao.sessao_da_banca.ainda_nao_comecou";

    /// <summary>A sessão começou, mas a tolerância de atraso da pessoa candidata ainda corre, e a falta não se registra.</summary>
    public const string FaltaAntesDaTolerancia = "uniplus.selecao.sessao_da_banca.falta_antes_da_tolerancia";

    /// <summary>O motivo da falta não foi informado, não é admitido pelo edital ou veio com a presença.</summary>
    public const string MotivoDaFaltaInvalido = "uniplus.selecao.sessao_da_banca.motivo_da_falta_invalido";

    /// <summary>A presença ou a falta da pessoa já está registrada como no pedido.</summary>
    public const string PresencaSemAlteracao = "uniplus.selecao.sessao_da_banca.presenca_sem_alteracao";

    /// <summary>O registro que a banca fez da pessoa na sessão não permite marcá-la de novo.</summary>
    public const string RemarcacaoImpedida = "uniplus.selecao.sessao_da_banca.remarcacao_impedida";

    /// <summary>O motivo da remarcação faltou ou foi informado em pedido que não o admite.</summary>
    public const string MotivoDaRemarcacaoInvalido = "uniplus.selecao.sessao_da_banca.motivo_da_remarcacao_invalido";
}
