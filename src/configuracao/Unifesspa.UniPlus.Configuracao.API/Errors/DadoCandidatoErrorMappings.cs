namespace Unifesspa.UniPlus.Configuracao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

/// <summary>Mapeamentos HTTP dos erros de Dado do candidato (UNI-REQ-0077, ADR-0111, ADR-0116).</summary>
internal static class DadoCandidatoErrorMappings
{
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Todos =
    [
        new(DadoCandidatoErrorCodes.FiltroDeOrigemInvalida, new DomainErrorMapping(StatusCodes.Status400BadRequest,
            "uniplus.configuracao.dado_candidato.filtro_de_origem_invalida", "Origem do filtro de dados do candidato inválida")),
        new(DadoCandidatoErrorCodes.CodigoObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.codigo_obrigatorio",
                "Código do dado é obrigatório")),

        new(DadoCandidatoErrorCodes.CodigoFormatoInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.codigo_formato_invalido",
                "Código do dado em formato inválido")),

        new(DadoCandidatoErrorCodes.NomeObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.nome_obrigatorio",
                "Nome do dado é obrigatório")),

        new(DadoCandidatoErrorCodes.NomeTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.nome_tamanho",
                "Tamanho do nome do dado inválido")),

        new(DadoCandidatoErrorCodes.DescricaoObrigatoria,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.descricao_obrigatoria",
                "Descrição do dado é obrigatória")),

        new(DadoCandidatoErrorCodes.ComponenteExibicaoInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.componente_exibicao_invalido",
                "Componente de exibição do dado fora do vocabulário fechado")),

        new(DadoCandidatoErrorCodes.DescricaoTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.descricao_tamanho",
                "Tamanho da descrição do dado inválido")),

        new(DadoCandidatoErrorCodes.DominioObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.dominio_obrigatorio",
                "Domínio do dado é obrigatório")),

        new(DadoCandidatoErrorCodes.DominioInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.dominio_invalido",
                "Domínio do dado fora do vocabulário fechado")),

        new(DadoCandidatoErrorCodes.CardinalidadeObrigatoria,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.cardinalidade_obrigatoria",
                "Cardinalidade do dado é obrigatória")),

        new(DadoCandidatoErrorCodes.CardinalidadeInvalida,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.cardinalidade_invalida",
                "Cardinalidade do dado fora do vocabulário fechado")),

        new(DadoCandidatoErrorCodes.FonteValoresInvalida,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.fonte_valores_invalida",
                "Fonte dos valores do dado fora do vocabulário fechado")),

        new(DadoCandidatoErrorCodes.FonteValoresObrigatoria,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.fonte_valores_obrigatoria",
                "Dado categórico precisa declarar a fonte dos seus valores")),

        new(DadoCandidatoErrorCodes.FonteValoresForaDeCategorico,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.fonte_valores_fora_de_categorico",
                "Só dado categórico declara a fonte dos seus valores")),

        new(DadoCandidatoErrorCodes.VariosValoresForaDeOpcao,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.varios_valores_fora_de_opcao",
                "Só dado de opção pode ter vários valores")),

        new(DadoCandidatoErrorCodes.FormatoInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.formato_invalido",
                "Formato do dado fora do vocabulário fechado")),

        new(DadoCandidatoErrorCodes.FormatoObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.formato_obrigatorio",
                "Dado de domínio texto precisa declarar o formato")),

        new(DadoCandidatoErrorCodes.FormatoForaDeTexto,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.formato_fora_de_texto",
                "Só dado de domínio texto declara formato")),

        new(DadoCandidatoErrorCodes.ClassificacaoAbaixoDoMinimoDoDominio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.classificacao_abaixo_do_minimo_do_dominio",
                "Classificação de proteção de dados incompatível com o domínio do dado")),

        new(DadoCandidatoErrorCodes.EscopoInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.escopo_invalido",
                "Escopo do dado fora do vocabulário fechado")),

        new(DadoCandidatoErrorCodes.EscopoObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.escopo_obrigatorio",
                "Escopo do dado é obrigatório")),

        new(DadoCandidatoErrorCodes.ClassificacaoProtecaoObrigatoria,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.classificacao_protecao_obrigatoria",
                "Classificação de proteção de dados do dado é obrigatória")),

        new(DadoCandidatoErrorCodes.ClassificacaoProtecaoInvalida,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.classificacao_protecao_invalida",
                "Classificação de proteção de dados do dado fora do vocabulário fechado")),

        new(DadoCandidatoErrorCodes.FinalidadeTratamentoObrigatoria,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.finalidade_tratamento_obrigatoria",
                "Finalidade do tratamento do dado é obrigatória")),

        new(DadoCandidatoErrorCodes.FinalidadeTratamentoTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.finalidade_tratamento_tamanho",
                "Finalidade do tratamento acima do tamanho máximo")),

        new(DadoCandidatoErrorCodes.HipoteseLegalObrigatoria,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.hipotese_legal_obrigatoria",
                "Hipótese legal de tratamento do dado é obrigatória")),

        new(DadoCandidatoErrorCodes.HipoteseLegalInvalida,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.hipotese_legal_invalida",
                "Hipótese legal de tratamento do dado fora do vocabulário fechado")),

        new(DadoCandidatoErrorCodes.HipoteseLegalIncompativelComClassificacao,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.hipotese_legal_incompativel_com_classificacao",
                "A hipótese legal não cabe na classificação de proteção do dado")),

        new(DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.definicao_do_dado_de_sistema_travada",
                "A definição do dado de sistema é travada: só o nome, a descrição e a proteção de dados se editam")),

        new(DadoCandidatoErrorCodes.VinculoExclusivoDeDadoDeSistema,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.vinculo_exclusivo_de_dado_de_sistema",
                "Dado do administrador é declarado ou derivado por regra")),

        new(DadoCandidatoErrorCodes.JaAtivo,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.ja_ativo",
                "O dado já está ativo")),

        new(DadoCandidatoErrorCodes.JaDesativado,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.ja_desativado",
                "O dado já está desativado")),

        new(DadoCandidatoErrorCodes.PontoResolucaoObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.ponto_resolucao_obrigatorio",
                "Ponto de resolução do dado é obrigatório")),

        new(DadoCandidatoErrorCodes.PontoResolucaoInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.ponto_resolucao_invalido",
                "Ponto de resolução do dado fora do conjunto canônico de fases")),

        new(DadoCandidatoErrorCodes.BindingObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.binding_obrigatorio",
                "Binding do dado é obrigatório")),

        new(DadoCandidatoErrorCodes.BindingFormatoInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.binding_formato_invalido",
                "Binding do dado em formato inválido")),

        new(DadoCandidatoErrorCodes.BindingPrefixoIncoerenteComOrigem,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.binding_prefixo_incoerente_com_origem",
                "Prefixo do binding incoerente com a origem do dado")),

        new(DadoCandidatoErrorCodes.BindingReferenciaRegraIncoerente,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.binding_referencia_regra_incoerente",
                "Binding de regra de derivação referencia outro dado, não o próprio")),

        new(DadoCandidatoErrorCodes.DerivadoPorRegraSoBooleanoOuCategorico,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.derivado_por_regra_so_booleano_ou_categorico",
                "Dado derivado por regra é booleano ou categórico")),

        new(DadoCandidatoErrorCodes.RegrasPadraoSoEmDerivadoPorRegra,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.regras_padrao_so_em_derivado_por_regra",
                "Só o dado derivado por regra tem regras padrão")),

        new(DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.regra_cita_dado_nao_citavel",
                "A regra cita dado que não entra em predicado")),

        new(DadoCandidatoErrorCodes.RegraCitaDadoDesativado,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.regra_cita_dado_desativado",
                "A regra passa a citar dado desativado")),

        new(DadoCandidatoErrorCodes.RegraCitaValorDesativado,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.regra_cita_valor_desativado",
                "A regra passa a citar valor desativado")),

        new(DadoCandidatoErrorCodes.ClassificacaoAbaixoDaDependencia,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.classificacao_abaixo_da_dependencia",
                "O derivado protege menos que um dado que ele cita")),

        new(DadoCandidatoErrorCodes.AgregadoSemDadoDeMembro,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.agregado_sem_dado_de_membro",
                "O dado de membro do agregado não pertence ao catálogo")),

        new(DadoCandidatoErrorCodes.AgregadoSobreDadoQueNaoEhCampoDeGrupo,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.agregado_sobre_dado_que_nao_eh_campo_de_grupo",
                "O agregado resume dado declarado de membro de grupo")),

        new(DadoCandidatoErrorCodes.AgregadoSobreDominioQueNaoAgrega,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.agregado_sobre_dominio_que_nao_agrega",
                "O agregado resume dado de membro booleano ou categórico")),

        new(DadoCandidatoErrorCodes.AgregadoNaoTemValoresProprios,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.agregado_nao_tem_valores_proprios",
                "Os valores do agregado são os do dado de membro")),

        new(DadoCandidatoErrorCodes.PontoResolucaoAnteriorADependencia,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.ponto_resolucao_anterior_a_dependencia",
                "O derivado resolve antes de um dado que ele cita")),

        new(DadoCandidatoErrorCodes.CicloEntreDerivados,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.ciclo_entre_derivados",
                "As regras fecham ciclo entre derivados")),

        new(DadoCandidatoErrorCodes.EixoNaoEditavelNoTipoDoDado,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.eixo_nao_editavel_no_tipo_do_dado",
                "Eixo que o tipo do dado não permite alterar")),

        new(DadoCandidatoErrorCodes.DominioNaoComportaOsValores,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.dominio_nao_comporta_os_valores",
                "O domínio novo não comporta os valores do dado")),

        new(DadoCandidatoErrorCodes.FonteNaoComportaOsValores,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.fonte_nao_comporta_os_valores",
                "A fonte nova não comporta os valores do dado")),

        new(DadoCandidatoErrorCodes.AlteracaoQuebraRegraPadraoDeOutroDado,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.alteracao_quebra_regra_padrao_de_outro_dado",
                "A alteração deixaria de valer a regra padrão de outro dado")),

        new(DadoCandidatoErrorCodes.AlteracaoQuebraAgregadoDoDado,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.alteracao_quebra_agregado_do_dado",
                "A alteração deixaria de valer o agregado do dado")),

        new(DadoCandidatoErrorCodes.AlteracaoQuebraModeloDeFormulario,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.alteracao_quebra_modelo_de_formulario",
                "A alteração deixaria de valer um modelo de formulário")),

        new(DadoCandidatoErrorCodes.AlteracaoQuebraRegraDeAplicabilidade,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.alteracao_quebra_regra_de_aplicabilidade",
                "A alteração deixaria de valer a regra de aplicabilidade de uma modalidade")),

        new(DadoCandidatoErrorCodes.RegraPadraoMalformada,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_candidato.regra_padrao_malformada",
                "A lista de regras, uma regra ou uma condição veio nula")),

        new(DadoCandidatoErrorCodes.CodigoJaExiste,
            new DomainErrorMapping(
                StatusCodes.Status409Conflict,
                "uniplus.configuracao.dado_candidato.codigo_ja_existe",
                "Já existe um dado com o código informado")),

        new(DadoCandidatoErrorCodes.ConflitoDeConcorrencia,
            new DomainErrorMapping(
                StatusCodes.Status409Conflict,
                "uniplus.configuracao.dado_candidato.conflito_de_concorrencia",
                "O dado foi alterado concorrentemente")),

        new(DadoCandidatoErrorCodes.NaoEncontrado,
            new DomainErrorMapping(
                StatusCodes.Status404NotFound,
                "uniplus.configuracao.dado_candidato.nao_encontrado",
                "Dado do candidato não encontrado")),
    ];
}
