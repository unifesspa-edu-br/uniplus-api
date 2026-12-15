namespace Unifesspa.UniPlus.Configuracao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

internal static class ListaDeConferenciaErrorMappings
{
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Todos =
    [
        new(ListaDeConferenciaErrorCodes.CodigoObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.codigo_obrigatorio", "Código da lista de conferência é obrigatório")),
        new(ListaDeConferenciaErrorCodes.CodigoFormatoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.codigo_formato_invalido", "Formato do código da lista de conferência inválido")),
        new(ListaDeConferenciaErrorCodes.CodigoJaExiste, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.configuracao.lista_de_conferencia.codigo_ja_existe", "Código da lista de conferência já existe")),
        new(ListaDeConferenciaErrorCodes.NomeObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.nome_obrigatorio", "Nome da lista de conferência é obrigatório")),
        new(ListaDeConferenciaErrorCodes.NomeTamanho, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.nome_tamanho", "Tamanho do nome da lista de conferência inválido")),
        new(ListaDeConferenciaErrorCodes.DescricaoTamanho, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.descricao_tamanho", "Tamanho da descrição da lista de conferência inválido")),
        new(ListaDeConferenciaErrorCodes.ProcessoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.configuracao.lista_de_conferencia.processo_nao_encontrado", "Processo seletivo não encontrado")),
        new(ListaDeConferenciaErrorCodes.NaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.configuracao.lista_de_conferencia.nao_encontrada", "Lista de conferência não encontrada")),
        new(ListaDeConferenciaErrorCodes.JaAtiva, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.ja_ativa", "Lista de conferência já está ativa")),
        new(ListaDeConferenciaErrorCodes.JaDesativada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.ja_desativada", "Lista de conferência já está desativada")),
        new(ListaDeConferenciaErrorCodes.ItemVazio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.item_vazio", "Item da lista de conferência vazio")),
        new(ListaDeConferenciaErrorCodes.ChaveRepetida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.chave_repetida", "Chave de item da lista de conferência repetida")),
        new(ListaDeConferenciaErrorCodes.TextoObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.texto_obrigatorio", "Texto do item da lista de conferência é obrigatório")),
        new(ListaDeConferenciaErrorCodes.TextoTamanho, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.texto_tamanho", "Tamanho do texto do item da lista de conferência inválido")),
        new(ListaDeConferenciaErrorCodes.TextoNaoGravavel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.configuracao.lista_de_conferencia.texto_nao_gravavel", "Texto da lista de conferência não pode ser gravado")),
    ];
}
