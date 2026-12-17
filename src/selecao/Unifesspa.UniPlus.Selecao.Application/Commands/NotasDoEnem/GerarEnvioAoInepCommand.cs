namespace Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Registra o envio da edição ao INEP e divide as inscrições em partes. Leva a versão da configuração em que o acesso foi
/// decidido, que o envio confere de novo depois de bloquear o processo.
/// </summary>
public sealed record GerarEnvioAoInepCommand(
    Guid ProcessoSeletivoId,
    Guid EtapaProcessoId,
    string Edicao,
    Guid VersaoConfiguracaoAutorizadaId,
    string? LeiauteCodigo,
    string? LeiauteVersao) : ICommand<Result<GeracaoDeEnvioDto>>;
