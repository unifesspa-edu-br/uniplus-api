namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Recusas do grafo de coleta e da derivação de dados do candidato. Todas são de configuração (422):
/// grafo ou regra mal formados. A edição é permitida só em rascunho; a recusa de mutação de processo
/// publicado é a geral (<c>ProcessoSeletivo.MutacaoPosPublicacaoBloqueada</c>). Os códigos usam
/// constantes e escapam do teste que confere os códigos de erro: são registrados à mão para não
/// caírem em 500.
/// </summary>
internal static class ErrosDaColetaDeDados
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        .. DosCamposColetados(),
        .. DasConfiguracoesDeDerivacao(),
        .. DasRegrasDeDerivacao(),
        .. DoGrafoConjuntoEDosDocumentos(),
        .. DoCongelamentoDosDados(),
    ];

    /// <summary>Grafo de coleta: a obrigatoriedade, a classificação de proteção, o componente e a duplicidade dos campos coletados.</summary>
    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosCamposColetados() =>
    [
        new("DadoColetado.ObrigatoriedadeInvalida", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.dado_coletado.obrigatoriedade_invalida", "Obrigatoriedade do campo inválida")),
        new("DadoColetado.DadoDuplicado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.dado_coletado.dado_duplicado", "O dado já é coletado por outro formulário do processo")),
        new("DadoColetado.PrecondicaoCitaDadoNaoColetado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.dado_coletado.precondicao_cita_dado_nao_coletado", "A regra de derivação cita um dado que este processo não coleta nem deriva")),
        new("DadoColetado.ClassificacaoProtecaoInvalida", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.dado_coletado.classificacao_protecao_invalida", "Classificação de proteção de dados fora do vocabulário fechado")),
        new("DadoColetado.ComponenteExibicaoInvalido", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.dado_coletado.componente_exibicao_invalido", "Componente de exibição fora do vocabulário fechado")),
    ];

    /// <summary>Alvo de derivação, resolvido pela Application: o dado configurado tem de existir e ser derivado com vínculo de regra de derivação.</summary>
    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DasConfiguracoesDeDerivacao() =>
    [
        new("ConfiguracaoDerivacaoDado.DadoDesconhecido", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_derivacao_dado.dado_desconhecido", "O dado derivado não pertence ao vocabulário de dados do candidato")),
        new("ConfiguracaoDerivacaoDado.DadoNaoDerivavel", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_derivacao_dado.dado_nao_derivavel", "O dado não é um alvo de derivação — só um dado derivado com binding de regra de derivação pode ter regras configuradas")),
        new("ConfiguracaoDerivacaoDado.CodigoDadoObrigatorio", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_derivacao_dado.codigo_dado_obrigatorio", "O código do dado derivado é obrigatório")),
        new("ConfiguracaoDerivacaoDado.SemRegras", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_derivacao_dado.sem_regras", "A derivação de um dado precisa de ao menos uma regra")),
        new("ConfiguracaoDerivacaoDado.OrdemRegraDuplicada", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_derivacao_dado.ordem_regra_duplicada", "Duas regras da mesma derivação têm a mesma ordem")),
        new("ConfiguracaoDerivacaoDado.RegrasComESemCodigo", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_derivacao_dado.regras_com_e_sem_codigo", "As regras de uma derivação contribuem código todas, ou nenhuma no derivado booleano")),
        new("ConfiguracaoDerivacaoDado.ContribuicaoIncoerenteComODominio", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_derivacao_dado.contribuicao_incoerente_com_o_dominio", "As regras do derivado booleano não contribuem código, e as do derivado categórico contribuem")),
        new("ConfiguracaoDerivacaoDado.CodigoDadoDuplicado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.configuracao_derivacao_dado.codigo_dado_duplicado", "Um dado tem mais de uma configuração de derivação neste processo")),
        new(ProcessoSeletivoErrorCodes.DerivacaoDaOferta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.derivacao_da_oferta", "O dado é derivado das modalidades que o processo oferta e não se configura no processo")),
    ];

    /// <summary>A forma de cada regra de derivação e das condições dela.</summary>
    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DasRegrasDeDerivacao() =>
    [
        new("RegraDerivacaoConfigurada.OrdemInvalida", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.regra_derivacao_configurada.ordem_invalida", "A ordem da regra não pode ser negativa")),
        new("RegraDerivacaoConfigurada.ContribuiEmBranco", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.regra_derivacao_configurada.contribui_em_branco", "O código contribuído pela regra não pode ficar em branco")),
        new("CondicaoRegraDerivacao.ClausulaInvalida", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.condicao_regra_derivacao.clausula_invalida", "O ordinal da cláusula da regra não pode ser negativo")),
    ];

    /// <summary>Ciclo das dependências pelos quatro motivos de dependência e os documentos do processo.</summary>
    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoGrafoConjuntoEDosDocumentos() =>
    [
        new("GrafoDependenciaConjunta.GrafoConjuntoComCiclo", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.grafo_dependencia_conjunta.grafo_conjunto_com_ciclo", "As dependências entre campos, dados, exigências, seções e termos da configuração formam um ciclo")),
        new("ProcessoSeletivo.DocumentoNaoEncontrado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.documento_nao_encontrado", "Documento do Edital não encontrado ou não pertence a este processo")),
        new("ProcessoSeletivo.DocumentoNaoEnviadoComoEdital", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.documento_nao_enviado_como_edital", "Somente um documento enviado como edital pode ser o documento do edital")),
        new("ProcessoSeletivo.DocumentoNaoConfirmado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.documento_nao_confirmado", "Somente um documento confirmado pode ser referenciado na publicação")),
    ];

    /// <summary>Congelamento dos parâmetros na publicação (UNI-REQ-0019): o vocabulário de dados é fechado e só cresce (ADR-0111), então estes
    /// códigos não deveriam ocorrer, mas precisam de mapeamento nomeado, não de um 500 genérico. Inclui a reconferência de coletabilidade,
    /// porque o catálogo pode reclassificar a origem de um dado depois que ele já virou campo coletado, e o dado de seleção cujo catálogo
    /// não declara valores de domínio nem é categórico conhecido do processo.</summary>
    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoCongelamentoDosDados() =>
    [
        new("ProcessoSeletivo.DadoCongeladoNaoEncontrado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.dado_congelado_nao_encontrado", "Dado citado em condição de gatilho não encontrado no catálogo de dados do candidato")),
        new("ProcessoSeletivo.PressupostoSemCadastro", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.pressuposto_sem_cadastro", "Dado citado pelas regras de um formulário não encontrado no catálogo de dados do candidato")),
        new("ProcessoSeletivo.DadoColetadoNaoMaisDeclarado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.dado_coletado_nao_mais_declarado", "Dado coletado deixou de ser declarado/vinculado a campo de inscrição no catálogo de dados do candidato")),
        new("ProcessoSeletivo.DadoDeSelecaoSemOrigemDeValores", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.dado_de_selecao_sem_origem_de_valores", "Dado de seleção sem origem conhecida de valores selecionáveis")),
    ];
}
