namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Recusas dos documentos exigidos e do vínculo deles com as fases.
/// </summary>
internal static class ErrosDosDocumentosExigidos
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        .. Exigencias(),
        .. ExigenciaDeEnvio(),
        .. ProtecaoDosDados(),
        .. FasesDasExigencias(),
        .. ReferenciasTemporais(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Exigencias() =>
    [
        new("DocumentoExigido.AplicabilidadeObrigatoria", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.aplicabilidade_obrigatoria", "A aplicabilidade da exigência documental é obrigatória")),
        new("DocumentoExigido.ConsequenciaDoDescumprimentoInvalida", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.consequencia_do_descumprimento_invalida", "Consequência do descumprimento da exigência inválida")),
        new("DocumentoExigido.CondicionalSemCondicao", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.condicional_sem_condicao", "A exigência condicional precisa de ao menos uma condição de aplicação")),
        new("DocumentoExigido.GeralComCondicao", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.geral_com_condicao", "A exigência geral não pode ter condição de aplicação ativa")),
        new("DocumentoExigido.FaseNaoPertenceAoProcesso", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.fase_nao_pertence_ao_processo", "A fase informada não pertence ao cronograma deste processo")),
        new("DocumentoExigido.DadosComprovadosInvalidos", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.dados_comprovados_invalidos", "Os dados comprovados pela exigência devem ser códigos de dado não repetidos")),
        new("DocumentoExigido.DadoComprovadoForaDoProcesso", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.dado_comprovado_fora_do_processo", "A exigência comprova um dado que o processo não coleta e que não é derivado do catálogo")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> ExigenciaDeEnvio() =>
    [
        new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioInexistente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.exigencia_de_envio_inexistente", "A exigência indicada para receber o arquivo não existe")),
        new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioPropria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.exigencia_de_envio_propria", "A exigência não pode indicar a si mesma")),
        new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioEmCadeia, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.exigencia_de_envio_em_cadeia", "A exigência indicada também usa o arquivo de outra")),
        new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioNaoAlcancaOPublico, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.exigencia_de_envio_nao_alcanca_o_publico", "A exigência indicada não é cobrada de todo o público")),
        new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioDeOutroFormulario, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.exigencia_de_envio_de_outro_formulario", "O arquivo de outro formulário ainda não pode ser reaproveitado")),
        new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioDeOutroTipo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.exigencia_de_envio_de_outro_tipo", "As duas exigências pedem tipos de documento diferentes")),
        new(DocumentoExigidoErrorCodes.ApresentacoesIncompativeisComAExigenciaDeEnvio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.apresentacoes_incompativeis_com_a_exigencia_de_envio", "A exigência pede mais do que a indicada recebe")),
        new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioNaInscricao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.exigencia_de_envio_na_inscricao", "Na inscrição, cada exigência ainda pede o próprio arquivo")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> ProtecaoDosDados() =>
    [
        new(ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.exigencia_menos_protegida_que_dado_comprovado", "O tipo de documento da exigência é menos protegido que um dado que ela comprova")),
        new("DocumentoExigido.CondicionalVaziaDeterminaResultado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.condicional_vazia_determina_resultado", "Exigência CONDICIONAL sem condição ativa que determina resultado nunca seria cobrada de ninguém")),
        new(ProcessoSeletivoErrorCodes.TipoDocumentoNoVinculoComProtecaoPendente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.tipo_documento_com_protecao_pendente", "O tipo de documento aguarda a aprovação do Representante do controlador e não aceita vínculo novo")),
        new(ProcessoSeletivoErrorCodes.TipoDocumentoComProtecaoPendente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.tipo_documento_com_protecao_pendente", "O tipo de documento exigido pelo processo aguarda a aprovação do Representante do controlador")),
        new(ProcessoSeletivoErrorCodes.DadoComProtecaoPendente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.dado_com_protecao_pendente", "O dado do candidato usado pelo processo aguarda a aprovação do Representante do controlador")),
        new(ProcessoSeletivoErrorCodes.TipoDocumentoDoVinculoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.tipo_documento_nao_encontrado", "Tipo de documento não encontrado no cadastro ou removido")),
        new(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.dado_de_formulario_nao_alcancado", "O dado citado na condição não é conhecido no ponto em que ela é usada")),
        new(DocumentoExigidoErrorCodes.DadoDeMembroForaDaRepeticao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_exigido.dado_de_membro_fora_da_repeticao", "O campo de grupo repetível só é citado pela exigência que repete por esse grupo")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> FasesDasExigencias() =>
    [
        new("FaseCronograma.ReferenciadaPorExigenciaViva", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.fase_cronograma.referenciada_por_exigencia_viva", "A fase é usada pela referência do prazo ou da validade de uma exigência documental")),
        new("FaseCronograma.EtapaDaFaseReferenciada", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.fase_cronograma.etapa_da_fase_referenciada", "A etapa que acontece na fase removida é referenciada pela classificação ou por um critério de desempate")),
        new("FaseCronograma.PermutacaoDeOrdemNaoSuportada", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.fase_cronograma.permutacao_de_ordem_nao_suportada", "A redefinição do cronograma troca a Ordem entre fases já existentes formando um ciclo fechado, que não pode ser persistido em uma única chamada")),
        new("CondicaoGatilho.ClausulaInvalida", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.condicao_gatilho.clausula_invalida", "O ordinal da cláusula não pode ser negativo")),
        new("ReferenciaTemporalDados.TipoObrigatorio", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.referencia_temporal_dados.tipo_obrigatorio", "O tipo de referência temporal é obrigatório")),
        new("ReferenciaTemporalDados.TipoDesconhecido", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.referencia_temporal_dados.tipo_desconhecido", "Tipo de referência temporal fora do catálogo fechado")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> ReferenciasTemporais() =>
    [
        new("ReferenciaTemporalDados.DataIncoerenteComTipo", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.referencia_temporal_dados.data_incoerente_com_tipo", "A data só é aceita (e é exigida) quando o tipo é DATA_ESPECIFICA")),
        new("ReferenciaTemporalDados.FaseIncoerenteComTipo", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.referencia_temporal_dados.fase_incoerente_com_tipo", "A fase de referência só é aceita (e é exigida) quando o tipo é INICIO_FASE ou FIM_FASE")),
        new("ReferenciaTemporalDados.FaseNaoPertenceAoProcesso", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.referencia_temporal_dados.fase_nao_pertence_ao_processo", "A fase de referência não pertence ao cronograma deste processo")),
        new("ProcessoSeletivo.ReferenciaTemporalDadosAusente", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.referencia_temporal_dados_ausente", "Uma regra cita FAIXA_ETARIA, mas nenhuma referência temporal de dados foi configurada")),
        new("ProcessoSeletivo.ReferenciaTemporalDadosFaseInexistente", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.referencia_temporal_dados_fase_inexistente", "A fase da referência temporal de dados não pertence (mais) ao cronograma")),
        new("ProcessoSeletivo.ReferenciaTemporalDadosExtremoAusente", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.referencia_temporal_dados_extremo_ausente", "A fase da referência temporal de dados não tem o extremo (início/fim) definido")),
        new("ProcessoSeletivo.ReferenciaTemporalDadosFimInscricaoIndisponivel", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.referencia_temporal_dados_fim_inscricao_indisponivel", "FIM_INSCRICAO exige uma fase que colete inscrição com Fim definido")),
        new("ProcessoSeletivo.DadoColetadoSemValoresOfertados", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.processo_seletivo.dado_coletado_sem_valores_ofertados", "O dado coletado é de seleção, mas o processo não declara nenhuma opção para ele")),
    ];
}
