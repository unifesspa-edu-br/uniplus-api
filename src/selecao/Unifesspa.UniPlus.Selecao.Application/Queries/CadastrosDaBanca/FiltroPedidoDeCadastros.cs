namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Os filtros da lista de cadastros como chegam no pedido.</summary>
public static class FiltroPedidoDeCadastros
{
    public const string SituacaoInvalida = "AvaliacaoDaConvocacao.FiltroDeSituacaoInvalido";

    /// <summary>A mesma recusa quando o filtro vem no corpo do pedido, que responde 422 e não 400.</summary>
    public const string SituacaoDaBuscaInvalida = "AvaliacaoDaConvocacao.SituacaoDaBuscaInvalida";

    private const string MensagemDaSituacao = "Situação inválida. Use um dos códigos publicados para a situação do cadastro.";

    /// <summary>Os filtros que chegam na consulta do endereço.</summary>
    public static Result<FiltroDeCadastros> Resolver(string? situacao, string? modalidade, Guid? chamadaId) =>
        Resolver(situacao, modalidade, chamadaId, SituacaoInvalida);

    /// <summary>Os filtros que chegam no corpo do pedido.</summary>
    public static Result<FiltroDeCadastros> ResolverDoCorpo(string? situacao, string? modalidade, Guid? chamadaId) =>
        Resolver(situacao, modalidade, chamadaId, SituacaoDaBuscaInvalida);

    private static Result<FiltroDeCadastros> Resolver(string? situacao, string? modalidade, Guid? chamadaId, string codigoDaRecusa)
    {
        Result<SituacaoDoCadastroNaBanca?> lida = FiltroPorCodigoPedido.Ler<SituacaoDoCadastroNaBanca>(situacao,
            new DomainError(codigoDaRecusa, MensagemDaSituacao));
        return lida.IsFailure
            ? Result<FiltroDeCadastros>.ValidationFailure([new FieldError("situacao", lida.Error!)])
            : Result<FiltroDeCadastros>.Success(new(lida.Value, string.IsNullOrEmpty(modalidade) ? null : modalidade, chamadaId));
    }
}
