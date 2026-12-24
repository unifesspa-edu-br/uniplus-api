namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using System.Collections.Generic;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Lê as causas pelas quais uma inscrição impede o cálculo da classificação, com o código, o rótulo e o que cada uma significa.</summary>
public sealed record ListarCausasDaPendenciaDoCalculoQuery : IQuery<IReadOnlyList<CodigoComDescricao<CausaDaPendenciaDoCalculo>>>;
