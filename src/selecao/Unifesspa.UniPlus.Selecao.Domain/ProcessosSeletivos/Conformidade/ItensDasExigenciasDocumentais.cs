namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens do painel sobre as exigências documentais e a consequência de indeferimento.</summary>
internal static class ItensDasExigenciasDocumentais
{
    private const string SufixoNaoConferido = "(não conferido por inteiro: a leitura recusou documento exigido, regra de documento ou a fase ou etapa citada por um documento exigido; corrija o que foi recusado para que este item possa ser conferido)";

    internal static IReadOnlyList<ItemConformidade> Avaliar(ConfiguracaoDeclarada configuracao, DadosDeModalidade dadosDeModalidade, ProtecaoVigenteDasExigencias? protecao) =>
    [
        ItemDosDocumentosSemRegra(configuracao),
        new ItemConformidade("exigencia_prazo_de_emissao_escolhido", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: prazo de emissão escolhido", SemCausa(configuracao, "PrazoDeEmissao.EscolhaNaoDeclarada")),
        new ItemConformidade("exigencia_validade_escolhida", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: validade escolhida", SemCausa(configuracao, "ValidadeDoDocumento.EscolhaNaoDeclarada")),
        new ItemConformidade("exigencia_data_de_referencia_resolvida", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: data de referência definida", ReferenciasResolvidas(configuracao)),
        new ItemConformidade("exigencia_condicional_vazia_determina_resultado", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: sem CONDICIONAL vazia que determina resultado", PendenciasDasExigencias.PendenciasDasExigenciasDocumentais(configuracao).Count == 0),
        new ItemConformidade("exigencia_no_formulario_da_sua_fase", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: declara o formulário a que pertence, entre os que a sua fase responde", PendenciasDasExigencias.PendenciasDoFormularioDasExigencias(configuracao).Count == 0 && !PendenciasDasExigencias.AlgumaCitaFormularioNaoLido(configuracao)),
        new ItemConformidade("exigencia_dado_comprovado_fora_do_processo", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: comprova só dados que o processo coleta ou que são derivados congelados na publicação", ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, protecao).Count == 0 && !ProtecaoDasExigencias.AlgumaComprovaDadoNaoLido(configuracao, protecao)),
        new ItemConformidade("exigencia_menos_protegida_que_dado_comprovado", DimensaoConformidade.ExigenciasDocumentais, "Exigência documental: o tipo de documento é tão protegido quanto o mais protegido dos dados que a exigência comprova", ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(configuracao, protecao).Count == 0),
        ItemPendenteSeLeituraRecusouDocumentoOuRegra(configuracao, "exigencia_usa_arquivo_de_exigencia_valida", "Exigência documental: a que usa o arquivo de outra indica exigência que recebe o envio de todo o público dela", ConferenciaDaExigenciaDeEnvio.Conferir(VinculoDeEnvio.DaConfiguracao(configuracao)).Count == 0),
        // A base legal do grupo com consequência própria não vem dos itens.
        ItemPendenteSeLeituraRecusouDocumentoOuRegra(configuracao, "exigencias_base_legal_nao_resolvida", "Base legal das exigências documentais", BaseLegalDasExigencias.Recusas(configuracao).Count == 0),
        .. ItensDasConsequenciasDoDescumprimento.Avaliar(configuracao, dadosDeModalidade),
    ];

    internal static ItemConformidade ItemPendenteSeLeituraRecusouDocumentoOuRegra(ConfiguracaoDeclarada configuracao, string codigo, string mensagem, bool semRecusa)
    {
        bool conferido = PartesRecusadasDasExigencias.DocumentosERegrasLidosPorInteiro(configuracao);
        return new ItemConformidade(codigo, DimensaoConformidade.ExigenciasDocumentais,
            conferido ? mensagem : $"{mensagem} {SufixoNaoConferido}", conferido && semRecusa);
    }

    private static ItemConformidade ItemDosDocumentosSemRegra(ConfiguracaoDeclarada configuracao)
    {
        IReadOnlyList<ExigenciasSemRegraDeDocumento.DocumentoSemRegra> semRegra = ExigenciasSemRegraDeDocumento.Avaliar(configuracao);
        return ItemPendenteSeLeituraRecusouDocumentoOuRegra(configuracao, ExigenciasSemRegraDeDocumento.CodigoDoItem,
            MensagemDaCobertura(semRegra), semRegra.Count == 0);
    }

    private static string MensagemDaCobertura(IReadOnlyList<ExigenciasSemRegraDeDocumento.DocumentoSemRegra> semRegra)
    {
        const string mensagem = "Documentos exigidos citados por uma regra de documento";
        if (semRegra.Count == 0) { return mensagem; }
        string nomes = string.Join("; ", semRegra.Select(static documento => documento.Descricao));
        string orientacao = semRegra.Any(static documento => documento.Opcional)
            ? $" Para documento opcional, {ExigenciasSemRegraDeDocumento.OrientacaoDaConsequencia}." : string.Empty;
        return $"{mensagem} (sem regra: {nomes}). Cite cada documento numa regra de documento.{orientacao}";
    }

    private static bool SemCausa(ConfiguracaoDeclarada configuracao, string codigo) =>
        !DatasDeReferenciaNoCronograma.ConferirCompletude(configuracao.Cronograma.CronogramaFases, configuracao.Exigencias.DocumentosExigidos, CaminhosDasExigencias.NaLista("exigencias", configuracao.Exigencias.DocumentosExigidos.Count))
            .Any(causa => causa.Error.Code == codigo);

    private static bool ReferenciasResolvidas(ConfiguracaoDeclarada configuracao) =>
        DatasDeReferenciaNoCronograma.ConferirConjunto(configuracao.Cronograma.CronogramaFases, configuracao.Exigencias.DocumentosExigidos, CaminhosDasExigencias.NaLista("exigencias", configuracao.Exigencias.DocumentosExigidos.Count)).Count == 0
        && SemCausa(configuracao, "DataDeReferenciaDoDocumento.DataDaFaseIndefinida")
        && SemCausa(configuracao, "DataDeReferenciaDoDocumento.FimDasInscricoesIndefinido");
}
