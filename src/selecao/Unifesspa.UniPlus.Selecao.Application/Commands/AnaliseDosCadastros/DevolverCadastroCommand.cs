namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using Domain.ValueObjects;

using DTOs.AnaliseDosCadastros;

using Kernel.Results;

using Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Devolve para nova análise um cadastro já decidido, com parecer ou só com a votação encerrada.</summary>
public sealed record DevolverCadastroCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    PrecondicaoIfMatch Precondicao, string? Justificativa) : ICommand<Result<CadastroDevolvidoDto>>
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(DevolverCadastroCommand);
}
