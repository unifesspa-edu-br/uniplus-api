namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Consulta os códigos e rótulos de OrigemDado.</summary>
public sealed record ListarOrigensDadoQuery : IQuery<IReadOnlyList<CodigoComRotulo<OrigemDado>>>;
