namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A sessão da banca que o pedido muda, o acesso de quem pede e a versão dela que essa pessoa leu.</summary>
public sealed record SessaoAAlterar(Guid ProcessoSeletivoId, AcessoAAgendaDasBancas Acesso, Guid SessaoId, PrecondicaoIfMatch Precondicao);
