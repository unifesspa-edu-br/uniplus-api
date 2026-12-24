namespace Unifesspa.UniPlus.Selecao.Application.Queries.PareceresDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Lê os filtros que a banca escreveu no endereço da consulta.</summary>
public static class FiltroPedidoDosPareceres
{
    public static Result<FiltroDosPareceres> Resolver(string? sentido, string? situacaoDoParecer, string? grupoDeCausas)
    {
        Result<SentidoDoMotivo?> sentidoLido = FiltroPorCodigoPedido.Ler<SentidoDoMotivo>(sentido, new DomainError(
            ParecerDaClassificacaoErrorCodes.FiltroDeSentidoInvalido, "Sentido inválido. Use um dos códigos publicados."));
        Result<FiltroPelaSituacaoDoParecer?> situacaoLida = FiltroPorCodigoPedido.Ler<FiltroPelaSituacaoDoParecer>(situacaoDoParecer, new DomainError(
            ParecerDaClassificacaoErrorCodes.FiltroDeSituacaoInvalido, "Situação do parecer inválida. Use um dos códigos publicados."));
        List<FieldError> recusas = [];
        if (sentidoLido.IsFailure) recusas.Add(new("sentido", sentidoLido.Error!));
        if (situacaoLida.IsFailure) recusas.Add(new("situacaoDoParecer", situacaoLida.Error!));
        return recusas.Count > 0
            ? Result<FiltroDosPareceres>.ValidationFailure(recusas)
            : Result<FiltroDosPareceres>.Success(new(sentidoLido.Value, situacaoLida.Value, string.IsNullOrEmpty(grupoDeCausas) ? null : grupoDeCausas));
    }
}
