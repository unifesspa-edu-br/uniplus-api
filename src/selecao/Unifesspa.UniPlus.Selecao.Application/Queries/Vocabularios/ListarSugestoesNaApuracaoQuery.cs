namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

/// <summary>Consulta as sugestões na apuração.</summary>
public sealed record ListarSugestoesNaApuracaoQuery : IQuery<IReadOnlyList<CodigoComRotulo<SugestaoNaApuracao>>>;
