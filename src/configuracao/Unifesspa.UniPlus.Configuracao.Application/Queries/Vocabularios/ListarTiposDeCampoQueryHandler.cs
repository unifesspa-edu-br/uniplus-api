namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Lista os tipos de campo do formulário, com código e rótulo, na ordem de declaração do enum.</summary>
public static class ListarTiposDeCampoQueryHandler
{
    public static IReadOnlyList<CodigoComRotulo<TipoDeCampo>> Handle(ListarTiposDeCampoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return [.. CatalogoDe<TipoDeCampo>.Valores().Select(CodigoComRotulo<TipoDeCampo>.De)];
    }
}
