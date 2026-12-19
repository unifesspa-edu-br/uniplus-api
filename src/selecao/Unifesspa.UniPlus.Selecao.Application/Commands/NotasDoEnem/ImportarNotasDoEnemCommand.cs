namespace Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Importa o arquivo de retorno do INEP de uma edição do ENEM. O conteúdo carrega os bytes porque o
/// hash do arquivo inteiro identifica a importação; o comando é despachado em memória, sem passar
/// pelo outbox. Leva a versão da configuração em que o acesso foi decidido, que a importação confere na preparação e de novo
/// depois de bloquear o processo.
/// </summary>
public sealed record ImportarNotasDoEnemCommand(
    Guid ProcessoSeletivoId,
    Guid EtapaProcessoId,
    string Edicao,
    AtoAutorizadoDaBanca AtoAutorizado,
    string? LeiauteCodigo,
    string? LeiauteVersao,
    byte[] Conteudo,
    ParteDoEnvioEmTexto Parte) : ICommand<Result<ImportacaoDeNotasDto>>;
