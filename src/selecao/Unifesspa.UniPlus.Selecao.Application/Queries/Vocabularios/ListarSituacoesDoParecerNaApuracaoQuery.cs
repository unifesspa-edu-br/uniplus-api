namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

/// <summary>Consulta as situações do parecer na apuração.</summary>
public sealed record ListarSituacoesDoParecerNaApuracaoQuery : IQuery<IReadOnlyList<CodigoComRotulo<SituacaoDoParecerNaApuracao>>>;
