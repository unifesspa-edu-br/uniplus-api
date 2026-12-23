namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Quem concluiu a pré-análise volta a ela para rever o que a pessoa reenviou.</summary>
public sealed record ReabrirPreAnaliseCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    PrecondicaoIfMatch Precondicao)
    : ICommand<Result<PreAnaliseReabertaDto>>;
