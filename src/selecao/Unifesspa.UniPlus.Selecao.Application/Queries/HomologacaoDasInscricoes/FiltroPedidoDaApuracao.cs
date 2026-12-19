namespace Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

/// <summary>Filtros da consulta da apuração.</summary>
public static class FiltroPedidoDaApuracao
{
    public const string SugestaoInvalida = "ApuracaoDaHomologacao.FiltroDeSugestaoInvalido";
    public const string SituacaoDoParecerInvalida = "ApuracaoDaHomologacao.FiltroDeSituacaoDoParecerInvalido";

    public static Result<FiltroDaApuracao> Resolver(string? sugestao, string? situacaoDoParecer, string? numeroDaInscricao)
    {
        Result<SugestaoPedida?> sugestaoLida = FiltroPorCodigoPedido.Ler<SugestaoPedida>(sugestao,
            new DomainError(SugestaoInvalida, "Sugestão inválida. Use um dos códigos publicados para a sugestão da homologação."));
        Result<SituacaoDoParecerPedida?> parecerLido = FiltroPorCodigoPedido.Ler<SituacaoDoParecerPedida>(situacaoDoParecer,
            new DomainError(SituacaoDoParecerInvalida, "Situação do parecer inválida. Use um dos códigos publicados para a situação do parecer."));
        List<FieldError> recusas = Recusas(sugestaoLida, parecerLido, numeroDaInscricao);
        return recusas.Count > 0
            ? Result<FiltroDaApuracao>.ValidationFailure(recusas)
            : Result<FiltroDaApuracao>.Success(new(sugestaoLida.Value, parecerLido.Value, string.IsNullOrEmpty(numeroDaInscricao) ? null : numeroDaInscricao));
    }

    private static List<FieldError> Recusas(Result<SugestaoPedida?> sugestao, Result<SituacaoDoParecerPedida?> parecer, string? numeroDaInscricao)
    {
        List<FieldError> recusas = [];
        if (sugestao.IsFailure) recusas.Add(new("sugestao", sugestao.Error!));
        if (parecer.IsFailure) recusas.Add(new("situacaoDoParecer", parecer.Error!));
        if (numeroDaInscricao?.Length > 20)
            recusas.Add(new("numeroDaInscricao", new(CodigosDeValidacao.Tamanho, "O número de inscrição deve ter no máximo 20 caracteres.")));
        return recusas;
    }
}
