namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens do painel sobre a coleta dos dados do candidato: referência temporal, derivação, citações dos formulários e dados coletáveis.</summary>
internal static class ItensDaColetaDeDados
{
    internal static IReadOnlyList<ItemConformidade> Avaliar(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros) =>
    [
        new ItemConformidade("referencia_temporal_ausente_com_gatilho_etario", DimensaoConformidade.ColetaDeDados, "Referência temporal dos dados do candidato: configurada quando alguma regra cita a faixa etária", !DatasDeReferenciaDosDados.Conferir(configuracao, cadastros).Any(static recusa => recusa.Error.Code == "ProcessoSeletivo.ReferenciaTemporalDadosAusente")),
        new ItemConformidade("referencia_temporal_fase_fora_do_cronograma", DimensaoConformidade.ColetaDeDados, "Referência temporal dos dados do candidato: a fase de referência pertence ao cronograma", !DatasDeReferenciaDosDados.Conferir(configuracao, cadastros).Any(static recusa => recusa.Error.Code == "ProcessoSeletivo.ReferenciaTemporalDadosFaseInexistente")),
        new ItemConformidade("referencia_temporal_extremo_da_fase_ausente", DimensaoConformidade.ColetaDeDados, "Referência temporal dos dados do candidato: início ou fim da fase de referência definido", !DatasDeReferenciaDosDados.Conferir(configuracao, cadastros).Any(static recusa => recusa.Error.Code == "ProcessoSeletivo.ReferenciaTemporalDadosExtremoAusente")),
        new ItemConformidade("referencia_temporal_fim_inscricao_indisponivel", DimensaoConformidade.ColetaDeDados, "Referência temporal dos dados do candidato: fase de coleta com Fim definido para FIM_INSCRICAO", !DatasDeReferenciaDosDados.Conferir(configuracao, cadastros).Any(static recusa => recusa.Error.Code == "ProcessoSeletivo.ReferenciaTemporalDadosFimInscricaoIndisponivel")),
        new ItemConformidade("modalidade_regra_cita_dado_nao_coletado", DimensaoConformidade.DistribuicaoVagas, "Modalidades: a regra de aplicabilidade cita só dados do candidato que o processo coleta ou deriva", RegrasDasModalidadesNaInscricao.Recusas(configuracao, cadastros.DadosDeModalidade).Count == 0 && !RegrasDasModalidadesNaInscricao.AlgumaCitaDadoNaoLido(configuracao, cadastros.DadosDeModalidade)),
        new ItemConformidade("derivacao_codigo_distinto_da_coleta", DimensaoConformidade.ColetaDeDados, "Cálculos: os códigos são diferentes dos dados e grupos do formulário", RegrasDaColeta.ColisoesDasDerivacoes(configuracao, configuracao.Coleta.RegrasDerivacao).Count == 0),
        new ItemConformidade("derivacao_dados_citados_inexistentes", DimensaoConformidade.ColetaDeDados, "Regras de derivação: os dados do candidato citados existem no processo", PendenciasDosDados.RecusasDeDadosCitados(configuracao, cadastros.DadosDeModalidade).Count == 0 && !PendenciasDosDados.AlgumCalculoCitaDadoNaoLido(configuracao)),
        new ItemConformidade("formulario_dado_ja_coletado_removido", DimensaoConformidade.ColetaDeDados, "Formulários: a inscrição continua coletando, no mesmo papel, todo dado que as versões publicadas já coletavam", PendenciasDosFormularios.PendenciasDeDadoJaColetadoRemovido(configuracao, cadastros.Historico).Count == 0),
        ItemDasRegrasDosFormularios(ConhecimentoDosDados.Da(configuracao, cadastros)),
        new ItemConformidade("formulario_campo_opcional_alimenta_regra", DimensaoConformidade.ColetaDeDados, "Formulários: campo que alimenta derivação, negação ou impedimento é obrigatório sempre que exibido", PendenciasDosDados.PendenciasDeCampoOpcionalQueAlimentaRegra(configuracao).Count == 0),
        ItemDaRepeticaoPorGrupo(configuracao, cadastros),
        new ItemConformidade("formulario_edicao_enem_sem_classificacao_enem", DimensaoConformidade.ColetaDeDados, "Formulários: só pedem as edições do ENEM com inscrição própria e cálculo local pelo ENEM", PendenciasDosFormularios.EdicaoDoEnemSemClassificacaoEnem(configuracao.Coleta.Campos, configuracao.Identidade.OrigemCandidatos ?? default, configuracao.Avaliacao.Classificacao) is null),
        .. ItensDosDadosColetaveis(configuracao),
    ];

    private static ItemConformidade ItemDasRegrasDosFormularios(ConhecimentoDosDados conhecimento) =>
        new("formulario_regra_cita_dado_conhecido", DimensaoConformidade.ColetaDeDados, "Formulários: toda regra cita só dado que o formulário conhece",
            ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Count == 0 && !ConferenciaDasRegrasDosFormularios.AlgumaCitaDadoNaoLido(conhecimento));

    private static ItemConformidade ItemDaRepeticaoPorGrupo(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros)
    {
        IReadOnlyList<RepeticaoDaExigencia> repeticoes = RepeticaoDaExigencia.DaConfiguracao(configuracao);
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(configuracao, cadastros);
        bool semRecusa = ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, repeticoes).Count == 0
            && !ConferenciaDaRepeticaoPorGrupo.AlgumaCitaGrupoNaoLido(conhecimento, repeticoes);
        return ItensDasExigenciasDocumentais.ItemPendenteSeLeituraRecusouDocumentoOuRegra(
            configuracao, "exigencia_repete_por_grupo_do_formulario",
            "Exigência documental: repete por grupo dos formulários, conhecido até a fase da exigência", semRecusa);
    }

    private static IReadOnlyList<ItemConformidade> ItensDosDadosColetaveis(ConfiguracaoDeclarada configuracao) =>
    [
        new ItemConformidade("dado_coletavel_sem_valores_ofertados", DimensaoConformidade.ColetaDeDados, "Dado do candidato com opções definidas pelo processo: há pelo menos uma opção disponível", PendenciasDosDados.PendenciasDeDadoColetadoSemValoresOfertados(configuracao).Count == 0),
        new ItemConformidade("dado_coletavel_municipio_citado_fora_da_area_do_fada", DimensaoConformidade.ColetaDeDados, "Dado do candidato com os municípios do FADA: a condição cita só município da área", PendenciasDosDados.RecusasDeMunicipioDoFadaForaDaArea(configuracao).Count == 0),
    ];
}
