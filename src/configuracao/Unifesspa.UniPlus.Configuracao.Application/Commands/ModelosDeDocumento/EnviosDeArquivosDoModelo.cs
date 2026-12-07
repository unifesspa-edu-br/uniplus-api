namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record IniciarEnvioDeArquivoDoModeloCommand(Guid ModeloId, string? Formato, string? NomeArquivo) : ICommand<Result<EnvioDeArquivoDoModeloDto>>;
public sealed record ConfirmarEnvioDeArquivoDoModeloCommand(Guid ModeloId, Guid ArquivoId, string? ETag) : ICommand<Result<ArquivoDoModeloDto>>;
public sealed record RetirarArquivoDoModeloCommand(Guid ModeloId, Guid ArquivoId) : ICommand<Result>;
public sealed record EnvioDeArquivoDoModeloDto(Guid Id, Uri UrlEnvio, string TipoDeMidia, DateTimeOffset ExpiraEm);
