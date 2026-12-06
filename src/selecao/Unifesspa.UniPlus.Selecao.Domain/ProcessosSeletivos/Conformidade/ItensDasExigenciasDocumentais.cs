namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens do painel sobre as exigências documentais e a consequência de indeferimento, na ordem do gate.</summary>
internal static class ItensDasExigenciasDocumentais
{
    internal static IReadOnlyList<ItemConformidade> Avaliar(ConfiguracaoDeclarada configuracao, DadosDeModalidade dadosDeModalidade, ProtecaoVigenteDasExigencias? protecao) =>
    [
        // A base legal do grupo com consequência própria não vem dos itens.
        new ItemConformidade("exigencias_base_legal_nao_resolvida", DimensaoConformidade.ExigenciasDocumentais, "Base legal das exigências documentais", BaseLegalDasExigencias.Recusas(configuracao).Count == 0),
        new ItemConformidade("exigencia_prazo_de_emissao_escolhido", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: prazo de emissão escolhido", SemCausa(configuracao, "PrazoDeEmissao.EscolhaNaoDeclarada")),
        new ItemConformidade("exigencia_validade_escolhida", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: validade escolhida", SemCausa(configuracao, "ValidadeDoDocumento.EscolhaNaoDeclarada")),
        new ItemConformidade("exigencia_data_de_referencia_resolvida", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: data de referência definida", ReferenciasResolvidas(configuracao)),
        new ItemConformidade("exigencia_condicional_vazia_determina_resultado", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: sem CONDICIONAL vazia que determina resultado", PendenciasDasExigencias.PendenciasDasExigenciasDocumentais(configuracao).Count == 0),
        new ItemConformidade("exigencia_no_formulario_da_sua_fase", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: declara o formulário a que pertence, entre os que a sua fase responde", PendenciasDasExigencias.PendenciasDoFormularioDasExigencias(configuracao).Count == 0),
        new ItemConformidade("exigencia_dado_comprovado_fora_do_processo", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: comprova só dados que o processo coleta ou que são derivados congelados na publicação", ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, protecao).Count == 0),
        new ItemConformidade("exigencia_menos_protegida_que_dado_comprovado", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: o tipo de documento é tão protegido quanto o mais protegido dos dados que a exigência comprova", ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(configuracao, protecao).Count == 0),
        .. ItensDasConsequenciasDoDescumprimento.Avaliar(configuracao, dadosDeModalidade),
    ];
    private static bool SemCausa(ConfiguracaoDeclarada configuracao, string codigo) =>
        !DatasDeReferenciaNoCronograma.ConferirCompletude(configuracao.Cronograma.CronogramaFases, configuracao.Exigencias.DocumentosExigidos, CaminhosDasExigencias.NaLista("exigencias", configuracao.Exigencias.DocumentosExigidos.Count))
            .Any(causa => causa.Error.Code == codigo);

    private static bool ReferenciasResolvidas(ConfiguracaoDeclarada configuracao) =>
        DatasDeReferenciaNoCronograma.ConferirConjunto(configuracao.Cronograma.CronogramaFases, configuracao.Exigencias.DocumentosExigidos, CaminhosDasExigencias.NaLista("exigencias", configuracao.Exigencias.DocumentosExigidos.Count)).Count == 0
        && SemCausa(configuracao, "DataDeReferenciaDoDocumento.DataDaFaseIndefinida")
        && SemCausa(configuracao, "DataDeReferenciaDoDocumento.FimDasInscricoesIndefinido");
}
