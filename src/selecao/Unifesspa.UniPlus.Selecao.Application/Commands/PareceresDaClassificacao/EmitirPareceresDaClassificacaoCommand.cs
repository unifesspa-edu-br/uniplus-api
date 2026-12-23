namespace Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="CalculoId">O cálculo que a banca consultou e sobre o qual dá o parecer.</param>
public sealed record EmitirPareceresDaClassificacaoCommand(
    Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid CalculoId, PedidoDoParecer Pedido) : ICommand<Result<ReciboDosPareceresDto>>;
