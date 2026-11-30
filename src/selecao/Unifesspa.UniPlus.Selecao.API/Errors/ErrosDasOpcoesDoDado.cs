namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Recusas da configuração das opções e dos limites de escolhas de um dado no processo, e das edições do ENEM aceitas.
/// </summary>
internal static class ErrosDasOpcoesDoDado
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        .. OrigemEFormaDasOpcoes(),
        .. LimitesDeEscolhas(),
        .. ReferenciasECompletude(),
        .. EdicoesDoEnem(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> OrigemEFormaDasOpcoes() =>
    [
        Mapear(OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel, "uniplus.selecao.opcoes_do_dado.origem_das_opcoes_incompativel", "Este dado não admite opções declaradas pelo processo"),
        Mapear(OpcoesDoDadoErrorCodes.GeridasPeloAtendimentoEspecializado, "uniplus.selecao.opcoes_do_dado.geridas_pelo_atendimento_especializado", "As opções deste dado vêm do atendimento especializado"),
        Mapear(OpcoesDoDadoErrorCodes.CodigoInvalido, "uniplus.selecao.opcoes_do_dado.codigo_invalido", "Informe um código válido para a opção"),
        Mapear(OpcoesDoDadoErrorCodes.RotuloInvalido, "uniplus.selecao.opcoes_do_dado.rotulo_invalido", "Informe um rótulo válido para a opção"),
        Mapear(OpcoesDoDadoErrorCodes.CodigoRepetido, "uniplus.selecao.opcoes_do_dado.codigo_repetido", "Cada opção deve aparecer uma única vez"),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> LimitesDeEscolhas() =>
    [
        Mapear(OpcoesDoDadoErrorCodes.LimitesNaoPermitidos, "uniplus.selecao.opcoes_do_dado.limites_nao_permitidos", "Os limites de escolhas só se aplicam a dados de vários valores"),
        Mapear(OpcoesDoDadoErrorCodes.QuantidadeMinimaInvalida, "uniplus.selecao.opcoes_do_dado.quantidade_minima_invalida", "A quantidade mínima de escolhas não pode ser negativa"),
        Mapear(OpcoesDoDadoErrorCodes.QuantidadeMaximaInvalida, "uniplus.selecao.opcoes_do_dado.quantidade_maxima_invalida", "A quantidade máxima de escolhas deve ser maior que zero"),
        Mapear(OpcoesDoDadoErrorCodes.QuantidadeMinimaMaiorQueMaxima, "uniplus.selecao.opcoes_do_dado.quantidade_minima_maior_que_maxima", "A quantidade mínima não pode superar a máxima"),
        Mapear(OpcoesDoDadoErrorCodes.QuantidadeMaximaMaiorQueOpcoes, "uniplus.selecao.opcoes_do_dado.quantidade_maxima_maior_que_opcoes", "A quantidade máxima não pode superar a quantidade de opções disponíveis"),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> ReferenciasECompletude() =>
    [
        Mapear(OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada, "uniplus.selecao.opcoes_do_dado.opcao_ainda_referenciada", "Uma condição ou regra ainda usa uma opção retirada"),
        Mapear(OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta, "uniplus.selecao.opcoes_do_dado.configuracao_incompleta", "Complete a configuração de opções e limites deste dado antes de publicar"),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> EdicoesDoEnem() =>
    [
        Mapear(EdicoesDoEnemErrorCodes.AnoDaEdicaoInvalido, "uniplus.selecao.edicoes_do_enem.ano_da_edicao_invalido", "Informe o ano da edição com quatro algarismos"),
        Mapear(EdicoesDoEnemErrorCodes.EdicaoSemLeiaute, "uniplus.selecao.edicoes_do_enem.edicao_sem_leiaute", "Não há leiaute de retorno do INEP disponível para esta edição"),
        Mapear(EdicoesDoEnemErrorCodes.QuantidadeMinimaNaoConfiguravel, "uniplus.selecao.edicoes_do_enem.quantidade_minima_nao_configuravel", "A quantidade mínima de edições do ENEM é sempre 1 e não pode ser configurada"),
        Mapear(EdicoesDoEnemErrorCodes.ConfiguracaoNaoPermitida, "uniplus.selecao.edicoes_do_enem.configuracao_nao_permitida", "As edições do ENEM exigem inscrição própria e cálculo local das notas do ENEM"),
    ];

    private static KeyValuePair<string, DomainErrorMapping> Mapear(string codigoDoDominio, string codigo, string titulo) =>
        new(codigoDoDominio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, codigo, titulo));
}
