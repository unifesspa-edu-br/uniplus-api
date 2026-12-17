namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Consulta as pessoas elegíveis para assinar por uma fase do rascunho.</summary>
public sealed record AssinantesElegiveisDoRascunhoQuery(Guid Id, string Chave) : IQuery<Result<IReadOnlyList<AssinanteElegivelDto>>>;

/// <summary>Pessoa elegível e unidade a que pertence.</summary>
public sealed record AssinanteElegivelDto(string Codigo, string Nome, UnidadeDoAssinanteDto Unidade)
{
    public override string ToString() => nameof(AssinanteElegivelDto);
}

/// <summary>Unidade de uma pessoa elegível.</summary>
public sealed record UnidadeDoAssinanteDto(string Nome, string Sigla);
