namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Consulta os códigos e rótulos de FonteValoresDado.</summary>
public sealed record ListarFontesValoresDadoQuery : IQuery<IReadOnlyList<CodigoComRotulo<FonteValoresDado>>>;
