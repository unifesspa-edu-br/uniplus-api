namespace Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Registra o envio da edição ao INEP e divide as inscrições em partes. Leva o ato da banca em que o acesso foi decidido: o
/// envio confere de novo a versão da configuração depois de bloquear o processo e grava a fase, a versão e a banca do ato.
/// </summary>
public sealed record GerarEnvioAoInepCommand(
    Guid ProcessoSeletivoId,
    Guid EtapaProcessoId,
    string Edicao,
    AtoAutorizadoDaBanca AtoAutorizado,
    string? LeiauteCodigo,
    string? LeiauteVersao) : ICommand<Result<GeracaoDeEnvioDto>>;
