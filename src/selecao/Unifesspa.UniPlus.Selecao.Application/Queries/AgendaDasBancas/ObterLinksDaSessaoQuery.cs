namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>Os links das salas de uma sessão. A rota já conferiu que quem consulta está designado à banca.</summary>
public sealed record ObterLinksDaSessaoQuery(AcessoAAgendaDasBancas Acesso, Guid SessaoId) : IQuery<Result<LinksDaSessaoDto>>;
