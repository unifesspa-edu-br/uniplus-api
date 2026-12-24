namespace Unifesspa.UniPlus.Selecao.Application.Commands.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Define o modo de distribuição das pessoas entre as bancas de uma análise.</summary>
/// <param name="Lugar">A análise.</param>
/// <param name="Forma">O modo pedido; nulo quando não foi informado ou não existe.</param>
/// <param name="Precondicao">A revisão que a unidade leu antes de decidir.</param>
public sealed record DefinirFormaDeEncaminhamentoCommand(
    LugarDaAnalise Lugar, FormaDeEncaminhamento? Forma, PrecondicaoIfMatch Precondicao) : ICommand<Result<FormaDeEncaminhamentoLidaDto>>;
