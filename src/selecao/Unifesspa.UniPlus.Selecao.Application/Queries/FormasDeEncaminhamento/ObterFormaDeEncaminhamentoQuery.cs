namespace Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>O modo de distribuição das pessoas entre as bancas de uma análise e o histórico das mudanças.</summary>
public sealed record ObterFormaDeEncaminhamentoQuery(LugarDaAnalise Lugar) : IQuery<Result<FormaDeEncaminhamentoLidaDto>>;
