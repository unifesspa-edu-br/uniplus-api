namespace Unifesspa.UniPlus.Configuracao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

/// <summary>Mapeamentos HTTP dos erros de Valor de domínio de dado do candidato (ADR-0116).</summary>
internal static class DadoValorDominioErrorMappings
{
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Todos =
    [
        new(DadoValorDominioErrorCodes.NaoPermitidoForaDeCategorico,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.nao_permitido_fora_de_categorico",
                "Só dado categórico tem valores de domínio próprios")),

        new(DadoValorDominioErrorCodes.NaoPermitidoForaDeFonteGlobal,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.nao_permitido_fora_de_fonte_global",
                "Valores de domínio só são declarados no catálogo quando a fonte dos valores é global")),

        new(DadoValorDominioErrorCodes.CodigoObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.codigo_obrigatorio",
                "Código do valor de domínio é obrigatório")),

        new(DadoValorDominioErrorCodes.CodigoFormatoInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.codigo_formato_invalido",
                "Código do valor do dado fora do formato")),

        new(DadoValorDominioErrorCodes.CodigoDuplicado,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.codigo_duplicado",
                "Já existe um valor de domínio com este código neste dado")),

        new(DadoValorDominioErrorCodes.DescricaoObrigatoria,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.descricao_obrigatoria",
                "Descrição do valor de domínio é obrigatória quando a origem do dado é DECLARADO")),

        new(DadoValorDominioErrorCodes.DescricaoTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.descricao_tamanho",
                "Tamanho da descrição do valor de domínio inválido")),

        new(DadoValorDominioErrorCodes.OrientacaoTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.orientacao_tamanho",
                "Tamanho da orientação do valor de domínio inválido")),

        new(DadoValorDominioErrorCodes.OrdemInvalida,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.ordem_invalida",
                "Ordem do valor de domínio não pode ser negativa")),

        new(DadoValorDominioErrorCodes.OrdemComCodigoDesconhecido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.ordem_com_codigo_desconhecido",
                "A ordem cita um valor que o dado não tem")),

        new(DadoValorDominioErrorCodes.OrdemComCodigoRepetido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.ordem_com_codigo_repetido",
                "A ordem repete um valor")),

        new(DadoValorDominioErrorCodes.OrdemSemTodosOsValores,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.ordem_sem_todos_os_valores",
                "A ordem deve trazer todos os valores do dado")),

        new(DadoValorDominioErrorCodes.NaoEncontrado,
            new DomainErrorMapping(
                StatusCodes.Status404NotFound,
                "uniplus.configuracao.dado_valor_dominio.nao_encontrado",
                "Valor de domínio não encontrado neste dado")),

        new(DadoValorDominioErrorCodes.JaAtivo,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.ja_ativo",
                "O valor já está ativo")),

        new(DadoValorDominioErrorCodes.JaDesativado,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.dado_valor_dominio.ja_desativado",
                "O valor já está desativado")),
    ];
}
