namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cascata;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

/// <summary>
/// Recusas da cascata de remanejamento de cotas (UNI-REQ-0056) e da coerência dela com as ofertas do processo.
/// </summary>
internal static class ErrosDaCascataDeRemanejamento
{
    private static string Opcao => CoerenciaDoPreenchimentoComAsOfertas.OpcaoDaCascataCitada;

    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        .. DaRegraDaCascata(),
        .. DaSequenciaDeDestinos(),
        .. DaAplicabilidadeDasModalidades(),
    ];

    /// <summary>Campos, regra e matriz da cascata e o fallback dela.</summary>
    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaRegraDaCascata() =>
    [
        new("ConfiguracaoCascataRemanejamento.FallbackObrigatorio", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_cascata_remanejamento.fallback_obrigatorio", "O código de fallback é obrigatório e precisa casar com o vocabulário de modalidade")),
    ];

    /// <summary>Limites, ordem e repetição dos destinos de cada origem.</summary>
    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaSequenciaDeDestinos() =>
    [
        new("ConfiguracaoCascataRemanejamento.SemDestinos", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_cascata_remanejamento.sem_destinos", "A cascata precisa de ao menos um destino")),
        new("ConfiguracaoCascataRemanejamento.ExcedeLimiteDeOrigens", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_cascata_remanejamento.excede_limite_de_origens", "A cascata excede o limite de 8 origens")),
        new("ConfiguracaoCascataRemanejamento.ExcedeLimiteDeDestinos", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_cascata_remanejamento.excede_limite_de_destinos", "A cascata excede o limite de 56 destinos")),
        new("ConfiguracaoCascataRemanejamento.CodigoInvalido", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_cascata_remanejamento.codigo_invalido", "Código de modalidade fora do formato aceito ou acima de 60 caracteres")),
        new("ConfiguracaoCascataRemanejamento.OrdemDuplicadaNaOrigem", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_cascata_remanejamento.ordem_duplicada_na_origem", "A mesma origem tem mais de um destino na mesma posição de ordem")),
        new("ConfiguracaoCascataRemanejamento.OrdemInvalida", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_cascata_remanejamento.ordem_invalida", "A ordem do destino deve ser ≥ 1")),
        new("ConfiguracaoCascataRemanejamento.OrdemNaoContigua", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_cascata_remanejamento.ordem_nao_contigua", "A sequência de ordens de uma origem não é contígua a partir de 1")),
        new("ConfiguracaoCascataRemanejamento.DestinoDuplicado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_cascata_remanejamento.destino_duplicado", "A mesma origem repete o mesmo destino mais de uma vez")),
        new("ConfiguracaoCascataRemanejamento.OrigemIgualAoDestino", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_cascata_remanejamento.origem_igual_ao_destino", "Uma modalidade não pode remanejar para si mesma")),
    ];

    /// <summary>Coerência das regras de aplicabilidade e de remanejamento com a natureza da modalidade e com a lei.</summary>
    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaAplicabilidadeDasModalidades() =>
    [
        new(ProcessoSeletivoErrorCodes.CotaEAcaoAfirmativaDerivaveisJuntas, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.cota_e_acao_afirmativa_derivaveis_juntas", "As regras de aplicabilidade dão ao mesmo candidato uma cota da lei e uma ação afirmativa diferente da AC_PCD")),
        new(ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.regra_incoerente_com_a_natureza", "A regra de aplicabilidade de uma modalidade ofertada não tem a forma que a natureza dela pede")),
        new(ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.remanejamento_incoerente_com_a_natureza", "A regra de remanejamento de uma modalidade ofertada não é a que a natureza dela pede")),
        new(ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaDadoNaoColetado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.regra_de_modalidade_cita_dado_nao_coletado", "A regra de aplicabilidade de uma modalidade ofertada cita um dado que o processo não coleta nem deriva")),
        new(ProcessoSeletivoErrorCodes.CotasDaLeiDiferentesEntreOfertas, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.cotas_da_lei_diferentes_entre_ofertas", "Os cursos do processo ofertam conjuntos diferentes de cotas da lei")),
        new(CascataDeRemanejamentoErrorCodes.ForaDoRegimeFederal, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.cascata_fora_do_regime_federal", $"Uma modalidade com a regra {Opcao} está numa oferta que não usa regra de distribuição do ramo federal (Lei 12.711)")),
    ];
}
