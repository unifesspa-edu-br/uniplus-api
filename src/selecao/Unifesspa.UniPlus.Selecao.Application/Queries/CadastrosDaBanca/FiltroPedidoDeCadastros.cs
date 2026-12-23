namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Os filtros da lista de cadastros como chegam no pedido.</summary>
public static class FiltroPedidoDeCadastros
{
    public const string SituacaoInvalida = "AvaliacaoDaConvocacao.FiltroDeSituacaoInvalido";

    public static Result<FiltroDeCadastros> Resolver(string? situacao, string? modalidade, Guid? chamadaId)
    {
        Result<SituacaoDoCadastroNaBanca?> lida = FiltroPorCodigoPedido.Ler<SituacaoDoCadastroNaBanca>(situacao,
            new DomainError(SituacaoInvalida, "Situação inválida. Use um dos códigos publicados para a situação do cadastro."));
        return lida.IsFailure
            ? Result<FiltroDeCadastros>.ValidationFailure([new FieldError("situacao", lida.Error!)])
            : Result<FiltroDeCadastros>.Success(new(lida.Value, string.IsNullOrEmpty(modalidade) ? null : modalidade, chamadaId));
    }
}
