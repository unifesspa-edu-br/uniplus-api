namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

public sealed record AssumirCadastroCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId)
    : ICommand<Result<CadastroAssumidoDto>>;
