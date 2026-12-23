namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

public sealed record AtribuirCadastrosCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, IReadOnlyList<Guid>? AvaliacaoIds,
    Guid? DesignacaoId, string? Justificativa) : ICommand<Result<CadastrosAtribuidosDto>>
{
    // A justificativa é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(AtribuirCadastrosCommand);
}
