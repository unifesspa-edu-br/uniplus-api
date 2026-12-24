namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Lê as situações em que uma pessoa pode ficar num curso, num cálculo da classificação.</summary>
public sealed record ListarSituacoesNoCursoQuery : IQuery<IReadOnlyList<CodigoComRotulo<SituacaoNoCurso>>>;
