namespace Unifesspa.UniPlus.Selecao.Application.Commands.ApontamentosDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="CalculoId">O cálculo que a banca consultou e em que viu o erro.</param>
public sealed record ApontarErroNaClassificacaoCommand(
    Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid CalculoId, PedidoDeApontamento Pedido) : ICommand<Result<ReciboDoApontamentoDto>>;
