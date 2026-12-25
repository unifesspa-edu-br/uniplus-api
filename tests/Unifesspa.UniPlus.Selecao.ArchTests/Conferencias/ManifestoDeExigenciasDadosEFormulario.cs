namespace Unifesspa.UniPlus.Selecao.ArchTests.Conferencias;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As entradas do manifesto das exigências, dos dados coletados, do formulário e da derivação de dados.</summary>
internal static class ManifestoDeExigenciasDadosEFormulario
{
    internal static readonly Dictionary<Type, (string[] Congeladas, (string Propriedade, string Motivo)[] Excluidas)> Entradas = new()
    {
        [typeof(ExigenciasDeclaradas)] = (["DocumentosExigidos", "RegrasDeComprovacao"], []),
        [typeof(ColetaDeclarada)] = (
            ["Campos", "GruposColetados", "Formularios", "TermosExigidos", "OpcoesDosDados", "RegrasDerivacao", "ReferenciaTemporalDados"],
            [
                ("OpcoesDeclaradas", "Projeção das opções dos dados, sem os limites de escolhas."),
                ("EdicoesDoEnemDeclaradas", "Projeção de OpcoesDeclaradas: os códigos das edições do ENEM, na ordem declarada."),
                ("Itens", "Projeção de Campos que exclui os campos de grupos repetíveis."),
                ("FormulariosDeclarados", "Projeção de Formularios na forma que as regras de alcance e de código leem — recomputada, nunca persistida."),
            ]),

        // Documentos exigidos — exigencias[] real, CA-09 (exigenciaId
        // estável). Aplicabilidade entra porque é o que o resolvedor (fora deste
        // bloco) consome para correlacionar apresentação↔exigência.
        [typeof(DocumentoExigido)] = (
            [
                "Chave", "ExigenciaDeEnvioChave", "ExigidoNaFaseId", "ExigidoNaEtapaId", "FormularioCodigo", "TipoDocumentoOrigemId", "TipoDocumentoCodigo", "TipoDocumentoNome",
                "TipoDocumentoCategoria", "ClassificacaoProtecao", "FinalidadeTratamento", "HipoteseLegal", "DadosComprovados",
                "Aplicabilidade", "Obrigatorio", "ConsequenciaDoDescumprimento",
                "Condicoes", "BasesLegais", "PrazoDeEmissao", "Validade", "FormatosPermitidos",
                "TamanhoMaximoBytes", "Requisitos",
            ],
            [
                ("ProcessoSeletivoId", "FK interna — reconstruída junto com o grafo, nunca congelada (ADR-0110 D2)."),
                ("CondicoesNaOrdemRecebida", "Mesma coleção de Condicoes, na ordem do pedido, só para apontar o erro pela posição enviada."),
            ]),

        [typeof(CondicaoGatilho)] = (
            ["Clausula", "Dado", "Operador", "Valor"],
            [
                ("DocumentoExigidoId", "FK interna."),
                ("Posicao", "Posição enviada no pedido, só para apontar o erro; o envelope guarda as condições na ordem canônica."),
            ]),

        [typeof(DocumentoExigidoBaseLegal)] = (
            ["Referencia", "Abrangencia", "Situacao", "Observacao"],
            [("DocumentoExigidoId", "FK interna.")]),

        // A regra de documento referencia a exigência já presente no envelope.
        [typeof(RegraDeComprovacao)] = (
            [
                "RegraQueContemId", "Ordem", "Forma", "DocumentoExigidoId", "QuantidadeMinima", "ConsequenciaDoDescumprimento", "Itens",
                "BasesLegais", "Distincao", "GrupoDoFormularioParaRepeticao",
            ],
            [
                ("ProcessoSeletivoId", "FK interna — reconstruída junto com o grafo, nunca congelada (ADR-0110 D2)."),
                ("DocumentoExigido", "Navegação da regra de documento — o envelope congela DocumentoExigidoId (como `exigenciaId`, referenciando documentosExigidos.exigencias[]), não o objeto/conteúdo duplicado."),
            ]),

        [typeof(DistincaoDasApresentacoes)] = (
            ["Criterio", "DataReferencia", "OcorrenciasEsperadas"],
            [("ConferivelPelaContagem", "Derivada da chave e da ausência de ocorrências esperadas; não acrescenta conteúdo ao envelope.")]),

        [typeof(BaseLegalDaComprovacao)] = (
            ["Referencia", "Abrangencia", "Situacao", "Observacao"],
            [("RegraDeComprovacaoId", "FK interna.")]),

        [typeof(RequisitosDoDocumento)] = (
            ["FormatosPermitidos", "TamanhoMaximoBytes", "PrazoDeEmissao", "Validade"],
            [
                ("FormatosHerdados", "Indica a origem de edição; o envelope leva os formatos aplicados ao congelar."),
                ("TamanhoHerdado", "Indica a origem de edição; o envelope leva o tamanho aplicado ao congelar."),
            ]),

        [typeof(ModeloDaExigencia)] = (["ModeloId", "Nome", "Arquivos"], []),
        [typeof(ArquivoDoModeloDaExigencia)] = (["Formato", "TamanhoBytes", "HashSha256", "ChaveNoAcervo"], []),

        [typeof(PrazoDeEmissao)] = (["Escolha", "Valor", "Unidade", "Referencia", "EfeitoForaDoPrazo"], []),
        [typeof(ValidadeDoDocumento)] = (["Escolha", "Referencia", "EfeitoDoVencimento"], []),
        [typeof(DataDeReferenciaDoDocumento)] = (["Tipo", "Data", "FaseId"], []),

        // Formatos permitidos — substitui o campo singular FormatoPermitido?
        // (enum, fora do alcance deste manifesto — EDoDominio exclui enums).
        [typeof(FormatosPermitidos)] = (["Qualquer", "Lista"], []),
        [typeof(FormatoPermitidoEntry)] = (["Formato", "TamanhoMaximoBytesMax"], []),

        // A POLÍTICA crua (B-03) — insumo de ProcessoSeletivo.ResolverDataReferenciaDados.
        // A DateOnly resolvida (dataReferenciaDados) é output derivado, não uma propriedade
        // de entidade — não passa por este manifesto (é lida diretamente do método).
        [typeof(ReferenciaTemporalDados)] = (
            ["Tipo", "Data", "FaseId"],
            []),

        [typeof(FormulariosDonosDosDadosCalculados.DonoDoDado)] = (["Dado", "FormularioCodigo"], []),

        [typeof(DatasDeReferenciaDosDados.DataDoDado)] = (["Dado", "Data", "FaseDeOrigemId"], []),

        // Coleta de dados + derivação — congeladas nos blocos de topo
        // `dadosColetados`/`regrasDerivacao` e testemunhadas no grafo conjunto (`grafoDependencia`).
        // Rotulo/TipoDeCampo/Obrigatorio — a apresentação do campo no
        // formulário de inscrição, congelada junto do dado no mesmo bloco `dadosColetados`.
        [typeof(DadoColetado)] = (
            ["DadoCodigo", "PaginaCodigo", "Ordem", "Rotulo", "TipoDeCampo", "Obrigatoriedade", "Ajuda", "PedirConfirmacao", "Restricoes", "Impedimento", "OrigemValores", "Formato", "ClassificacaoProtecao", "HipoteseLegal", "FinalidadeTratamento", "Descricao", "ComponenteExibicao", "Precondicoes"],
            [
                ("ProcessoSeletivoId", "FK interna — reconstruída junto com o grafo, nunca congelada (ADR-0110 D2)."),
                ("GrupoColetadoId", "FK interna do campo de grupo — o campo é congelado dentro do grupo, em `gruposColetados`."),
                ("FormularioId", "FK interna — o documento cita o formulário do item pelo código, e o vínculo é reconstruído junto com o grafo."),
                ("SemPrecondicao", "Derivada de Precondicoes — congelá-la duplicaria a fonte de verdade."),
                ("DadosCitados", "Derivada das Precondicoes, da Obrigatoriedade e das Restricoes — a lista de citações é recomputada, nunca persistida."),
                ("Condicoes", "Derivada das Precondicoes, da Obrigatoriedade e das Restricoes — recomputada, nunca persistida."),
                ("OpcoesDoProcesso", "Derivada de OrigemValores — congelá-la duplicaria a fonte de verdade."),
                ("Exibicao", "Derivada das Precondicoes — o predicado é recomputado, nunca persistido."),
                ("Apresentacao", "Agrupa Rotulo, TipoDeCampo, Ajuda e PedirConfirmacao, já congelados um a um — congelar o grupo duplicaria a fonte de verdade."),
                ("Regras", "Agrupa Precondicoes, Obrigatoriedade, Restricoes e Impedimento, já congelados um a um — congelar o grupo duplicaria a fonte de verdade."),
            ]),

        // Grupos repetíveis (UNI-REQ-0146) — congelados no bloco de topo `gruposColetados`, com os
        // campos de cada ocorrência na mesma forma dos itens de `dadosColetados`.
        [typeof(GrupoColetado)] = (
            ["Codigo", "PaginaCodigo", "Ordem", "Rotulo", "Minimo", "Maximo", "IncluiCandidato", "Exibicao", "Obrigatoriedade", "Subitens"],
            [
                ("ProcessoSeletivoId", "FK interna — reconstruída junto com o grafo, nunca congelada (ADR-0110 D2)."),
                ("FormularioId", "FK interna — o documento cita o formulário do grupo pelo código, e o vínculo é reconstruído junto com o grafo."),
                ("DadosCitados", "Derivada da exibição e da obrigatoriedade — recomputada, nunca persistida."),
                ("Condicoes", "Derivada das regras do grupo e dos campos — recomputada, nunca persistida."),
                ("Ocorrencias", "Agrupa Minimo, Maximo e IncluiCandidato, já congelados um a um — congelar o grupo duplicaria a fonte de verdade."),
                ("Regras", "Agrupa Exibicao e Obrigatoriedade, já congeladas uma a uma — congelar o grupo duplicaria a fonte de verdade."),
            ]),

        // Opções declaradas pelo processo — congeladas nos valores selecionáveis do
        // dado coletado de fonte do processo, e reconstruídas deles pelo decoder.
        [typeof(OpcoesDoDado)] = (["DadoCodigo", "Opcoes", "QuantidadeMinimaDeEscolhas", "QuantidadeMaximaDeEscolhas"], []),
        [typeof(OpcaoDoDado)] = (
            ["DadoCodigo", "Codigo", "Rotulo", "Ordem"],
            [("ProcessoSeletivoId", "FK interna — reconstruída junto com o grafo, nunca congelada (ADR-0110 D2).")]),

        [typeof(FormularioProcesso)] = (
            ["Codigo", "FaseId", "Obrigatorio", "Titulo", "ConsequenciaDaFaltaDeEnvio", "PrazoDeEnvio", "ModeloDeOrigem", "Paginas", "EtapaProdutoraChave", "PermiteEnviarComOCadastroEmAnalise"],
            [
                ("ProcessoSeletivoId", "FK interna — reconstruída junto com o grafo, nunca congelada (ADR-0110 D2)."),
                ("Declarado", "Agrupa Codigo, FaseId e Obrigatorio — recomputado, nunca persistido."),
                ("Estrutura", "Derivada das páginas — a forma que a estrutura do formulário confere, recomputada."),
            ]),

        [typeof(ModeloDeOrigem)] = (["Id", "Codigo", "Nome"], []),

        [typeof(JanelaDeTempo)] = (
            ["Inicio", "Fim"],
            [
                ("Completa", "Derivada dos extremos — recomputada, nunca persistida."),
                ("Invertida", "Derivada dos extremos — recomputada, nunca persistida."),
                ("ExtremoAusente", "Derivada dos extremos — recomputada, nunca persistida."),
            ]),

        [typeof(FormularioDeclarado)] = (
            [],
            [
                ("Codigo", "Agrupamento recomputado do formulário — o documento congela o formulário, não esta visão."),
                ("FaseId", "Agrupamento recomputado do formulário — o documento congela o formulário, não esta visão."),
                ("Obrigatorio", "Agrupamento recomputado do formulário — o documento congela o formulário, não esta visão."),
            ]),

        [typeof(TermoDeclarado)] = (
            [],
            [
                ("Codigo", "Agrupamento recomputado do termo — o documento congela o termo, não esta visão."),
                ("Ordem", "Agrupamento recomputado do termo — o documento congela o termo, não esta visão."),
                ("Exibicao", "Agrupamento recomputado do termo — o documento congela o termo, não esta visão."),
                ("Obrigatoriedade", "Agrupamento recomputado do termo — o documento congela o termo, não esta visão."),
            ]),

        [typeof(CodigoDoFormulario)] = (["Valor"], []),

        [typeof(PaginaDoFormulario)] = (
            ["Codigo", "Ordem", "Tipo", "Bloco", "Titulo", "Descricao", "Aviso", "Exibicao"],
            [
                ("FormularioProcessoId", "FK interna."),
                ("Estrutura", "Derivada dos campos da página — recomputada, nunca persistida."),
                ("DadosCitados", "Derivada da Exibicao — recomputada, nunca persistida."),
                ("Condicoes", "Derivada da Exibicao — recomputada, nunca persistida."),
            ]),

        [typeof(TermoExigidoFormulario)] = (
            ["Codigo", "Ordem", "TermoId", "VersaoId", "TermoCodigo", "VersaoNumero", "Nome", "Texto", "BaseLegal", "HashVersao", "Exibicao", "Obrigatoriedade"],
            [
                ("ProcessoSeletivoId", "FK interna — reconstruída junto com o grafo, nunca congelada (ADR-0110 D2)."),
                ("Declarado", "Agrupa Codigo, Ordem, Exibicao e Obrigatoriedade — recomputado, nunca persistido."),
                ("DadosCitados", "Derivada da exibição e da obrigatoriedade — recomputada, nunca persistida."),
                ("Condicoes", "Derivada da exibição e da obrigatoriedade — recomputada, nunca persistida."),
                ("FormularioId", "FK interna — o termo é congelado dentro do formulário que o exige, e o vínculo é reconstruído junto com o grafo."),
            ]),

        [typeof(CondicaoPrecondicaoDado)] = (
            ["Clausula", "Dado", "Operador", "Valor"],
            [("DadoColetadoId", "FK interna.")]),

        [typeof(ConfiguracaoDerivacaoDado)] = (
            ["CodigoDado", "Regras"],
            [
                ("ProcessoSeletivoId", "FK interna — reconstruída junto com o grafo, nunca congelada (ADR-0110 D2)."),
                ("DadosCitados", "Derivada das condições das regras — recomputada, nunca persistida."),
                ("Booleano", "Derivada das contribuições das regras — recomputada, nunca persistida."),
                ("CodigosContribuidos", "Derivada das contribuições das regras — recomputada, nunca persistida."),
            ]),

        [typeof(RegraDerivacaoConfigurada)] = (
            ["Ordem", "Contribui", "Condicoes"],
            [("ConfiguracaoDerivacaoDadoId", "FK interna.")]),

        [typeof(CondicaoRegraDerivacao)] = (
            ["Clausula", "Dado", "Operador", "Valor"],
            [("RegraDerivacaoConfiguradaId", "FK interna.")]),
    };
}
