namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>Lista os tipos de restrição de valor declaráveis, todos ou os que cabem no tipo de campo pedido.</summary>
public static class ListarTiposRestricaoValorQueryHandler
{
    public static Result<IReadOnlyList<CodigoComRotulo<TipoRestricaoValor>>> Handle(ListarTiposRestricaoValorQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<TipoDeCampo?> campo = FiltroPorCodigoPedido.Ler<TipoDeCampo>(query.TipoDeCampo, new DomainError(
            RestricaoValorErrorCodes.FiltroDeTipoDeCampoInvalido,
            "Tipo de campo inválido. Use um dos códigos publicados para o tipo de campo."));

        return campo.IsFailure
            ? Result<IReadOnlyList<CodigoComRotulo<TipoRestricaoValor>>>.Failure(campo.Error!)
            : Result<IReadOnlyList<CodigoComRotulo<TipoRestricaoValor>>>.Success(Pares(campo.Value));
    }

    private static List<CodigoComRotulo<TipoRestricaoValor>> Pares(TipoDeCampo? campo)
    {
        IEnumerable<TipoRestricaoValor> tipos = campo is { } tipoDeCampo
            ? FormaDoItem.RestricoesQueCabemNoCampo(tipoDeCampo)
            : CatalogoDe<TipoRestricaoValor>.Valores().Where(static tipo => RestricoesDeValor.EhDeclaravel(tipo));

        return [.. tipos.Select(CodigoComRotulo<TipoRestricaoValor>.De)];
    }
}
