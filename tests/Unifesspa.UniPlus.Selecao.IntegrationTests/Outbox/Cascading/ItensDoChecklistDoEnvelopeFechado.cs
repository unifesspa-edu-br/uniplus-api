namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CatalogosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CheckpointsDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ItensDoChecklistDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PassosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PayloadsDoEnvelopeFechado;

internal static class ItensDoChecklistDoEnvelopeFechado
{
    /// <summary>
    /// O conjunto exato de itens que este exemplo produz: remover um item do checklist, ou
    /// acrescentar um item indevido marcado ok, muda este conjunto.
    /// </summary>
    internal static readonly string[] ItensEsperadosDoChecklist =
    [
        // ── PendenciaDeConformidade (itens estruturais originais) ──
        "atendimento_especializado_ausente",
        "distribuicao_vagas_ausente",
        "distribuicao_vagas_oferta_sem_nome",
        "opcoes_de_curso_nao_declaradas",
        "opcoes_de_curso_acima_das_ofertas",
        "classificacao_ausente",
        "cronograma_fases_ausente",
        "taxa_inscricao_nao_declarada",
        "taxa_inscricao_sem_fundamento_de_isencao",
        "exigencias_base_legal_nao_resolvida",
        "exigencia_sem_regra_de_documento",
        "exigencia_prazo_de_emissao_escolhido",
        "exigencia_validade_escolhida",
        "exigencia_condicao_cita_dado_conhecido",
        "exigencia_data_de_referencia_resolvida",
        "fada_nao_declarado",
        "fada_dado_de_elegibilidade",
        "criterios_desempate_ausentes",
        "classificacao_divisor_media_invalido",
        "classificacao_escala_nota_final_nao_declarada",
        "etapa_com_nota_sem_nota_maxima",
        "etapa_sem_nota_com_escala",
        "etapa_do_enem_com_escala",
        "nota_minima_da_regra_acima_da_nota_maxima",
        "etapa_com_nota_sem_forma_de_avaliacao",
        "etapa_sem_nota_com_forma_de_avaliacao",
        "etapa_sem_nota_com_itens_de_avaliacao",
        "etapa_com_itens_fora_da_nota_maxima",
        "etapa_humana_sem_regra_de_consolidacao",
        "etapa_humana_sem_passo_do_lancamento",
        "etapa_humana_sem_banca",
        "classificacao_resolucao_peso_area_enem_ausente",
        "classificacao_edicao_enem_nao_declarada",
        "distribuicao_vagas_oferta_sem_grupo_area_enem",
        "classificacao_grupo_area_enem_da_oferta_fora_do_quadro",

        // ── Conferências que a raiz aplica antes do agregador genérico ──
        "nome_do_processo_nao_declarado",
        "tipo_processo_nao_declarado",
        "unidade_administradora_nao_declarada",
        "origem_candidatos_nao_declarada",
        "identificador_legivel_nao_declarado",
        "localidade_nao_declarada",
        "algoritmo_contagem_prazo_nao_declarado",
        "calendario_vigente_ausente",
        "fuso_institucional_nao_reconhecido",
        // ── PendenciaDoCronograma ──
        "cronograma_fases_declaradas",
        "cronograma_fases_em_conjunto",
        "cronograma_fase_agrupadora_sem_etapa_pontuada",
        "cronograma_etapa_declara_a_fase",
        "cronograma_inscricao_propria_sem_fase_de_coleta",
        "cronograma_homologacao_das_inscricoes_exigida",
        "cronograma_homologacao_das_inscricoes_com_ciclo_recursal",
        "cronograma_homologacao_das_inscricoes_com_confirmacao_do_inep",
        "cronograma_importacao_do_inep_antes_da_homologacao",
        "cronograma_fase_que_coleta_inscricao_sem_janela",
        "cronograma_fase_sem_unidade_responsavel",
        "cronograma_janela_de_isencao",
        "cronograma_fase_sem_definitivo_sem_data_final",
        "cronograma_vagas_sem_fase_que_produz_resultado",
        "cronograma_precedencia_entre_fases",
        "cronograma_conclusao_do_ciclo_recursal",
        "cronograma_ancora_do_recurso",
        "cronograma_ancora_do_recurso_da_etapa",
        "cronograma_candidatos_atendidos_das_bancas",
        "cronograma_procedimento_de_recurso",
        "cronograma_formulario_do_recurso",
        "cronograma_efeito_suspensivo_aceito",
        "cronograma_etapa_fora_da_janela_da_fase",
        "cronograma_tipo_de_ato_com_versao_vigente",
        "cronograma_resultado_declarado_com_papel",
        "cronograma_tipo_que_congela_nao_eh_resultado",
        "cronograma_tipo_de_ato_unico_declarado_uma_vez",
        "cronograma_banca_de_recursos_sem_candidatos_atendidos",
        "cronograma_recurso_com_banca_que_julga",
        "cronograma_instancia_superior_admitida_pelo_tipo_de_banca",
        "cronograma_instancia_superior_com_banca_da_segunda_instancia",
        "cronograma_banca_da_segunda_instancia_com_recurso_para_julgar",
        "cronograma_uma_banca_da_segunda_instancia_por_fase_ou_etapa",
        "cronograma_homologacao_das_inscricoes_com_banca",
        "cronograma_banca_da_consulta_ao_inep_definida",
        "cronograma_importacao_externa_com_banca_de_importacao_de_candidatos",
        "cronograma_banca_com_regra_de_deliberacao",
        "cronograma_forma_de_atribuicao_do_recurso",
        "cronograma_quem_avaliou_com_impedimento",
        "cronograma_quem_avaliou_com_outra_banca",
        "cronograma_criterio_de_atribuicao_do_recurso",
        "cronograma_redesignacao_de_recurso",
        "cronograma_quem_avaliou_com_decisao_de_uma_pessoa",
        "cronograma_banca_que_julga_o_recurso_nao_se_aplica",
        "cronograma_banca_que_julga_o_recurso_divergente",
        "cronograma_criterios_de_atribuicao_do_recurso_diferentes",
        "cronograma_votacao_do_recurso_aceita",
        "cronograma_banca_com_o_minimo_de_integrantes",
        "prova_presencial",
        "cidade_de_prova_nos_formularios",
        "motivos_escolhidos_ativos_no_cadastro",
        "motivos_escolhidos_de_tipo_declarado_pelo_lugar",
        "motivos_cobrem_as_decisoes_do_processo",
        "etapa_correcao_independente_com_dois_corretores",
        "etapas_declaradas",
        "etapas_em_conjunto",
        // ── PendenciaPreCanonicalizacao ──
        "exigencia_condicional_vazia_determina_resultado",
        "exigencia_no_formulario_da_sua_fase",
        "exigencia_dado_comprovado_fora_do_processo",
        "exigencia_menos_protegida_que_dado_comprovado",
        "exigencia_usa_arquivo_de_exigencia_valida",
        // consequências do descumprimento (exigência, grupo, modalidade, banca e formulário)
        "exigencia_acrescimo_nao_oferecido",
        "grupo_acrescimo_nao_oferecido",
        "exigencia_sem_modalidade_em_questao",
        "grupo_sem_modalidade_em_questao",
        "exigencia_consequencia_incoerente_com_acao_da_vaga",
        "grupo_consequencia_incoerente_com_acao_da_vaga",
        "exigencia_retira_a_modalidade_sem_ampla_concorrencia",
        "grupo_retira_a_modalidade_sem_ampla_concorrencia",
        "modalidade_retira_a_modalidade_sem_ampla_concorrencia",
        "banca_acrescimo_nao_oferecido",
        "banca_sem_modalidade_em_questao",
        "banca_retira_a_modalidade_sem_ampla_concorrencia",
        "formulario_consequencia_em_formulario_facultativo",
        "formulario_consequencia_em_formulario_da_inscricao",
        "formulario_acrescimo_nao_oferecido",
        "formulario_sem_modalidade_em_questao",
        "formulario_retira_a_modalidade_sem_ampla_concorrencia",
        "referencia_temporal_ausente_com_gatilho_etario",
        "referencia_temporal_fase_fora_do_cronograma",
        "referencia_temporal_extremo_da_fase_ausente",
        "referencia_temporal_fim_inscricao_indisponivel",
        "modalidade_regra_cita_dado_nao_coletado",
        "derivacao_codigo_distinto_da_coleta",
        "derivacao_dados_citados_inexistentes",
        "formulario_dado_ja_coletado_removido",
        "formulario_regra_cita_dado_conhecido",
        "formulario_campo_opcional_alimenta_regra",
        "exigencia_repete_por_grupo_do_formulario",
        "formulario_edicao_enem_sem_classificacao_enem",
        "dado_coletavel_sem_valores_ofertados",
        "dado_coletavel_municipio_citado_fora_da_area_do_fada",
        "formulario_inscricao_ausente",
        "importacao_do_resultado",
        "formulario_pos_importacao_sem_obrigatorio",
        "formulario_inscricao_sem_edicao_enem",
        "formulario_fase_incoerente",
        "formulario_prazo_de_envio_fora_da_fase",
        "formulario_isencao_sem_taxa",
        "formulario_chamadas_sem_obrigatorio",
        "formulario_item_fora_de_secao",
        "formulario_itens_em_excesso",
        "modalidade_regra_de_aplicabilidade_divergente",
        "modalidade_regra_incoerente_com_a_natureza",
        "modalidade_remanejamento_incoerente_com_a_natureza",
        "modalidade_cotas_da_lei_diferentes_entre_ofertas",
        "derivacao_cota_e_acao_afirmativa_juntas",
        "grafo_dependencia_com_ciclo",
        "desempate_area_enem_citada_por_dois_criterios",
        "desempate_area_enem_sem_quadro",
        "desempate_area_enem_fora_do_quadro",
    ];
}
