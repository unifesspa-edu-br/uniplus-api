namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>Os códigos de recusa das condições da retificação (UNI-REQ-0211, UNI-REQ-0212).</summary>
public static class RetificacaoErrorCodes
{
    /// <summary>O preenchimento publicado mudou depois da publicação de resultado da classificação.</summary>
    public const string PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda = "Retificacao.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda";

    /// <summary>A versão da regra de ordem de alocação mudou depois da publicação de resultado da classificação.</summary>
    public const string OrdemDeAlocacaoComResultadoDaClassificacaoNaoMuda = "Retificacao.OrdemDeAlocacaoComResultadoDaClassificacaoNaoMuda";

    /// <summary>A linha de remanejamento diverge da publicada.</summary>
    public const string RemanejamentoPublicadoAlterado = "Retificacao.RemanejamentoPublicadoAlterado";

    public const string PrazoVencidoAindaEmEncerramento = "Retificacao.PrazoVencidoAindaEmEncerramento";

    /// <summary>Uma configuração de fase em andamento que não pode mudar foi alterada.</summary>
    public const string FaseEmAndamentoAlterada = "Retificacao.FaseEmAndamentoAlterada";

    /// <summary>A fase concluída mudou: o que ela declara fica integral.</summary>
    public const string FaseConcluidaAlterada = "Retificacao.FaseConcluidaAlterada";

    /// <summary>O término da fase sem definitivo, que já concluiu, foi prorrogado depois que uma fase posterior começou.</summary>
    public const string ProrrogacaoComFasePosteriorIniciada = "Retificacao.ProrrogacaoComFasePosteriorIniciada";

    /// <summary>A fase que já começou teve o início alterado.</summary>
    public const string InicioDeFaseIniciadaAlterado = "Retificacao.InicioDeFaseIniciadaAlterado";

    /// <summary>A oferta de curso em que há inscrição enviada saiu do documento.</summary>
    public const string OfertaComInscricaoNaoSai = "Retificacao.OfertaComInscricaoNaoSai";

    /// <summary>A modalidade em que há inscrição enviada saiu da oferta.</summary>
    public const string ModalidadeConcorridaNaoSai = "Retificacao.ModalidadeConcorridaNaoSai";

    /// <summary>O valor da taxa mudou, ou o processo passou de gratuito a cobrado ou de cobrado a gratuito, havendo inscrição enviada.</summary>
    public const string TaxaComInscricaoNaoMuda = "Retificacao.TaxaComInscricaoNaoMuda";

    /// <summary>Os critérios de isenção da taxa mudaram havendo pedido de isenção feito.</summary>
    public const string CriteriosDeIsencaoComPedidoNaoMudam = "Retificacao.CriteriosDeIsencaoComPedidoNaoMudam";

    /// <summary>A etapa que já começou teve o início alterado.</summary>
    public const string InicioDeEtapaIniciadaAlterado = "Retificacao.InicioDeEtapaIniciadaAlterado";

    /// <summary>O término da fase de inscrição foi antecipado; prorrogar é aceito.</summary>
    public const string TerminoDaInscricaoAntecipado = "Retificacao.TerminoDaInscricaoAntecipado";

    /// <summary>O término de uma fase em andamento foi antecipado.</summary>
    public const string TerminoDeFaseEmAndamentoAntecipado = "Retificacao.TerminoDeFaseEmAndamentoAntecipado";

    /// <summary>O término do período de isenção foi antecipado: o período não se reduz.</summary>
    public const string PeriodoDeIsencaoReduzido = "Retificacao.PeriodoDeIsencaoReduzido";

    /// <summary>O término do período de isenção já encerrado foi alterado: o período encerrado não reabre.</summary>
    public const string PeriodoDeIsencaoEncerradoReaberto = "Retificacao.PeriodoDeIsencaoEncerradoReaberto";

    /// <summary>A retificação muda a regra ou os dados de um resultado preliminar publicado, e o bloco não declara o novo ciclo.</summary>
    public const string CicloNovoNaoDeclarado = "Retificacao.CicloNovoNaoDeclarado";

    /// <summary>O bloco declara novo ciclo para um item sem resultado preliminar publicado e com o ciclo ainda aberto.</summary>
    public const string CicloNovoDeItemSemPreliminarAberto = "Retificacao.CicloNovoDeItemSemPreliminarAberto";

    /// <summary>A fase nova já começou no instante da retificação.</summary>
    public const string FaseNovaJaIniciada = "Retificacao.FaseNovaJaIniciada";

    /// <summary>A etapa nova foi incluída em uma fase iniciada.</summary>
    public const string EtapaNovaEmFaseIniciada = "Retificacao.EtapaNovaEmFaseIniciada";

    /// <summary>A banca nova foi incluída em uma fase concluída.</summary>
    public const string BancaNovaEmFaseConcluida = "Retificacao.BancaNovaEmFaseConcluida";

    /// <summary>A lista de assinantes mudou em fase com item atingido publicado.</summary>
    public const string ItemExecutadoComAssinaturaAlterada = "Retificacao.ItemExecutadoComAssinaturaAlterada";

    /// <summary>A banca com designação de pessoa não pode ser retirada.</summary>
    public const string BancaComDesignacaoNaoSai = "Retificacao.BancaComDesignacaoNaoSai";
    public const string BancaComAtoPraticadoNaoSai = "Retificacao.BancaComAtoPraticadoNaoSai";

    /// <summary>A banca cuja análise tem pessoas numa portaria sem outra análise da mesma unidade não pode ser retirada.</summary>
    public const string BancaComPessoasNaPortariaNaoSai = "Retificacao.BancaComPessoasNaPortariaNaoSai";

    /// <summary>A retificação muda no documento algo além do início e do fim de fases e etapas, que é o que ela aceita hoje.</summary>
    public const string AlteracaoAindaNaoAceita = "Retificacao.AlteracaoAindaNaoAceita";

    /// <summary>O documento usa, de outro formulário, dado que ele não coletou em todas as versões publicadas.</summary>
    public const string DadoAusenteDeVersaoPublicada = "Retificacao.DadoAusenteDeVersaoPublicada";

    /// <summary>O dado que o formulário de inscrição já coleta saiu do formulário ou mudou de papel, de item para campo de grupo ou de um grupo para outro.</summary>
    public const string DadoJaColetadoRemovido = "Retificacao.DadoJaColetadoRemovido";

    /// <summary>Um eixo do dado já coletado, ou a operação do agregado de grupo já usado, mudou em relação ao que a versão publicada congelou.</summary>
    public const string EixoDoDadoJaColetadoAlterado = "Retificacao.EixoDoDadoJaColetadoAlterado";
}
