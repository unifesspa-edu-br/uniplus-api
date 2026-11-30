namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens do painel sobre a coleta dos dados do candidato: referência temporal, derivação, citações dos formulários e dados coletáveis.</summary>
internal static class ItensDaColetaDeFatos
{
    internal static IReadOnlyList<ItemConformidade> Avaliar(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros) =>
    [
        new ItemConformidade("referencia_temporal_ausente_com_gatilho_etario", DimensaoConformidade.ColetaDeFatos, "Referência temporal dos dados do candidato: configurada quando alguma regra cita a faixa etária", !DatasDeReferenciaDosDados.Conferir(configuracao, cadastros).Any(static recusa => recusa.Error.Code == "ProcessoSeletivo.ReferenciaTemporalFatosAusente")),
        new ItemConformidade("referencia_temporal_fase_fora_do_cronograma", DimensaoConformidade.ColetaDeFatos, "Referência temporal dos dados do candidato: a fase de referência pertence ao cronograma", !DatasDeReferenciaDosDados.Conferir(configuracao, cadastros).Any(static recusa => recusa.Error.Code == "ProcessoSeletivo.ReferenciaTemporalFatosFaseInexistente")),
        new ItemConformidade("referencia_temporal_extremo_da_fase_ausente", DimensaoConformidade.ColetaDeFatos, "Referência temporal dos dados do candidato: início ou fim da fase de referência definido", !DatasDeReferenciaDosDados.Conferir(configuracao, cadastros).Any(static recusa => recusa.Error.Code == "ProcessoSeletivo.ReferenciaTemporalFatosExtremoAusente")),
        new ItemConformidade("referencia_temporal_fim_inscricao_indisponivel", DimensaoConformidade.ColetaDeFatos, "Referência temporal dos dados do candidato: fase de coleta com Fim definido para FIM_INSCRICAO", !DatasDeReferenciaDosDados.Conferir(configuracao, cadastros).Any(static recusa => recusa.Error.Code == "ProcessoSeletivo.ReferenciaTemporalFatosFimInscricaoIndisponivel")),
        new ItemConformidade("modalidade_regra_cita_fato_nao_coletado", DimensaoConformidade.DistribuicaoVagas, "Modalidades: a regra de aplicabilidade cita só dados do candidato que o processo coleta ou deriva", RegrasDasModalidadesNaInscricao.Recusas(configuracao, cadastros.FatosDeModalidade).Count == 0),
        new ItemConformidade("derivacao_fatos_citados_inexistentes", DimensaoConformidade.ColetaDeFatos, "Regras de derivação: os dados do candidato citados existem no processo", PendenciasDosFatos.PendenciaDeFatosCitados(configuracao) is null),
        new ItemConformidade("formulario_fato_ja_coletado_removido", DimensaoConformidade.ColetaDeFatos, "Formulários: a inscrição continua coletando, no mesmo papel, todo dado que as versões publicadas já coletavam", PendenciasDosFormularios.PendenciaDeFatoJaColetadoRemovido(configuracao, cadastros.Historico) is null),
        new ItemConformidade("formulario_regra_cita_dado_conhecido", DimensaoConformidade.ColetaDeFatos, "Formulários: toda regra cita só dado que o formulário conhece", ConferenciaDasRegrasDosFormularios.Conferir(ConhecimentoDosFatos.Da(configuracao, cadastros)).Count == 0),
        new ItemConformidade("formulario_campo_opcional_alimenta_regra", DimensaoConformidade.ColetaDeFatos, "Formulários: campo que alimenta derivação, negação ou impedimento é obrigatório sempre que exibido", PendenciasDosFatos.PendenciaDeCampoOpcionalQueAlimentaRegra(configuracao) is null),
        new ItemConformidade("exigencia_repete_por_grupo_do_formulario", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: repete por grupo dos formulários, conhecido até a fase da exigência", ConferenciaDaRepeticaoPorGrupo.Conferir(ConhecimentoDosFatos.Da(configuracao, cadastros), RepeticaoDaExigencia.DaConfiguracao(configuracao)).Count == 0),
        new ItemConformidade("formulario_edicao_enem_sem_classificacao_enem", DimensaoConformidade.ColetaDeFatos, "Formulários: só pedem a edição do ENEM quando a classificação é baseada em ENEM", PendenciasDosFormularios.EdicaoDoEnemSemClassificacaoEnem(configuracao.Coleta.Campos, configuracao.Avaliacao.Classificacao) is null),
        new ItemConformidade("fato_coletavel_sem_valores_ofertados", DimensaoConformidade.ColetaDeFatos, "Dado do candidato com opções definidas pelo processo: há pelo menos uma opção disponível", PendenciasDosFatos.PendenciaDeFatoColetadoSemValoresOfertados(configuracao) is null),
        new ItemConformidade("fato_coletavel_municipio_citado_fora_da_area_do_fada", DimensaoConformidade.ColetaDeFatos, "Dado do candidato com os municípios do FADA: a condição cita só município da área", PendenciasDosFatos.PendenciaDeMunicipioDoFadaForaDaArea(configuracao) is null),
    ];
}
