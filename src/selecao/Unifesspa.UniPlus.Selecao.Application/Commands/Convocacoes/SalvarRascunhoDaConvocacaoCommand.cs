namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Guarda, sem enviar, o que o dono do token preencheu de um formulário de uma convocação dele.</summary>
public sealed record SalvarRascunhoDaConvocacaoCommand(
    Guid ProcessoSeletivoId, FormularioPedido Formulario, RascunhoDaConvocacaoRequest Request, PrecondicaoIfMatch Precondicao)
    : ICommand<Result<FormularioDaConvocacaoDto>>;
