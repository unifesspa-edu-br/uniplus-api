namespace Unifesspa.UniPlus.Configuracao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

/// <summary>Mapeamentos HTTP dos erros de Modalidade de concorrência (UNI-REQ-0011).</summary>
internal static class ModalidadeErrorMappings
{
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Todos =
    [
        new(ModalidadeErrorCodes.NomeObrigatorio,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.modalidade.nome_obrigatorio",
                "Nome da modalidade é obrigatório")),

        new(ModalidadeErrorCodes.NomeTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.modalidade.nome_tamanho",
                "Tamanho do nome da modalidade inválido")),

        new(ModalidadeErrorCodes.NomeJaExiste,
            new DomainErrorMapping(
                StatusCodes.Status409Conflict,
                "uniplus.configuracao.modalidade.nome_ja_existe",
                "Já existe uma modalidade ativa com este nome")),

        new(ModalidadeErrorCodes.DescricaoTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.modalidade.descricao_tamanho",
                "Tamanho da descrição da modalidade inválido")),

        new(ModalidadeErrorCodes.EstruturaProtegidaNaoEditavel,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.modalidade.estrutura_protegida_nao_editavel",
                "A modalidade admite alteração apenas de nome, descrição e base legal")),

        new(ModalidadeErrorCodes.BaseLegalTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.modalidade.base_legal_tamanho",
                "Tamanho da base legal da modalidade inválido")),

        new(ModalidadeErrorCodes.NaoEncontrada,
            new DomainErrorMapping(
                StatusCodes.Status404NotFound,
                "uniplus.configuracao.modalidade.nao_encontrada",
                "Modalidade não encontrada")),
    ];
}
