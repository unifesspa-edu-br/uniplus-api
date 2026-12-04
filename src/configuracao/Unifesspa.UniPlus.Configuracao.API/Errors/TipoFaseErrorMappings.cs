namespace Unifesspa.UniPlus.Configuracao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

/// <summary>Mapeamentos HTTP dos erros de Tipo de fase (UNI-REQ-0139).</summary>
internal static class TipoFaseErrorMappings
{
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Todos =
    [
        new(TipoFaseErrorCodes.CodigoObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.codigo_obrigatorio",
                "Código do tipo de fase é obrigatório")),

        new(TipoFaseErrorCodes.CodigoFormatoInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.codigo_formato_invalido",
                "Código do tipo de fase em formato inválido")),

        new(TipoFaseErrorCodes.CodigoForaDoConjuntoCanonico,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.codigo_fora_do_conjunto_canonico",
                "Código da fase fora do conjunto canônico")),

        new(TipoFaseErrorCodes.CodigoJaExiste,
            new DomainErrorMapping(
                StatusCodes.Status409Conflict,
                "uniplus.configuracao.tipo_fase.codigo_ja_existe",
                "Já existe um tipo de fase ativo com este código")),

        new(TipoFaseErrorCodes.NomeObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.nome_obrigatorio",
                "Nome do tipo de fase é obrigatório")),

        new(TipoFaseErrorCodes.NomeTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.nome_tamanho",
                "Tamanho do nome do tipo de fase inválido")),

        new(TipoFaseErrorCodes.DescricaoTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.descricao_tamanho",
                "Tamanho da descrição do tipo de fase inválido")),

        new(TipoFaseErrorCodes.AgrupaEtapasApenasAvaliacao,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.agrupa_etapas_apenas_avaliacao",
                "Apenas a fase de avaliação agrupa etapas pontuadas")),

        new(TipoFaseErrorCodes.SolicitacaoIsencaoApenasNaFaseDeIsencao,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.solicitacao_isencao_apenas_na_fase_de_isencao",
                "Apenas a fase de solicitação de isenção abre a janela de pedido de isenção")),

        new(TipoFaseErrorCodes.ColetaInscricaoEIsencaoMutuamenteExclusivas,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.coleta_inscricao_e_isencao_mutuamente_exclusivas",
                "Uma fase não coleta inscrição e solicitação de isenção ao mesmo tempo")),

        new(TipoFaseErrorCodes.BaseLegalTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.base_legal_tamanho",
                "Tamanho da base legal do tipo de fase inválido")),

        new(TipoFaseErrorCodes.OrigemDataObrigatoria,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.origem_data_obrigatoria",
                "Origem da data do tipo de fase é obrigatória")),

        new(TipoFaseErrorCodes.OrigemDataInvalida,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.origem_data_invalida",
                "Origem da data do tipo de fase não é um dos códigos aceitos")),

        new(TipoFaseErrorCodes.UnidadeSugeridaNaoEncontrada,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.tipo_fase.unidade_sugerida_nao_encontrada",
                "Unidade sugerida do tipo de fase não encontrada ou não está mais viva")),

        new(TipoFaseErrorCodes.RemocaoBloqueadaPorProcessoSeletivo,
            new DomainErrorMapping(
                StatusCodes.Status409Conflict,
                "uniplus.configuracao.tipo_fase.remocao_bloqueada_por_processo_seletivo",
                "Tipo de fase citado por processo seletivo")),

        new(TipoFaseErrorCodes.NaoEncontrado,
            new DomainErrorMapping(
                StatusCodes.Status404NotFound,
                "uniplus.configuracao.tipo_fase.nao_encontrado",
                "Tipo de fase não encontrado")),
    ];
}
