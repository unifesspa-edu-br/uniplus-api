namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Consulta os tipos de restrição de valor que o administrador declara, com código e rótulo, podendo reduzi-los aos
/// que cabem no tipo de campo informado pelo código.
/// </summary>
/// <param name="TipoDeCampo">Código do tipo de campo; nulo ou vazio não filtra.</param>
public sealed record ListarTiposRestricaoValorQuery(string? TipoDeCampo = null)
    : IQuery<Result<IReadOnlyList<CodigoComRotulo<TipoRestricaoValor>>>>;
