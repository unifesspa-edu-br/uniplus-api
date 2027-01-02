namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Devolve a pré-análise concluída a quem a fez, por quem conduz a banca de análise.</summary>
/// <param name="AvaliacaoId">O cadastro da banca de análise, de que se chega à pré-análise.</param>
/// <param name="PreAnaliseId">A pré-análise que se devolve.</param>
public sealed record DevolverPreAnaliseCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    Guid PreAnaliseId, PrecondicaoIfMatch Precondicao, string? Justificativa) : ICommand<Result<PreAnaliseDevolvidaDto>>
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(DevolverPreAnaliseCommand);
}
