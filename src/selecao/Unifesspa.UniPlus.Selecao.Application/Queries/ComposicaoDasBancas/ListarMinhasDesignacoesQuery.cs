namespace Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Pedido das designações da conta autenticada.</summary>
public sealed record ListarMinhasDesignacoesQuery : IQuery<Result<IReadOnlyList<MinhaDesignacaoDto>>>;
