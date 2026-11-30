namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Consulta os códigos e rótulos de EscopoDado.</summary>
public sealed record ListarEscoposDadoQuery : IQuery<IReadOnlyList<CodigoComRotulo<EscopoDado>>>;
