namespace Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Registra o envio da edição ao INEP e divide as inscrições em partes.
/// </summary>
public sealed record GerarEnvioAoInepCommand(
    Guid ProcessoSeletivoId,
    Guid EtapaProcessoId,
    string Edicao,
    string? LeiauteCodigo,
    string? LeiauteVersao) : ICommand<Result<GeracaoDeEnvioDto>>;
