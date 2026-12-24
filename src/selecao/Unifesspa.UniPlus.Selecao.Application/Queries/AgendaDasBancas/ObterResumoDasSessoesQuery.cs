namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>As chamadas que encaminharam convocações à banca, com a forma da sessão e o primeiro dia permitido de cada uma.</summary>
public sealed record ObterResumoDasSessoesQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado) : IQuery<ResumoDasSessoesDto>;
