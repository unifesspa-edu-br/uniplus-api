namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Muda o cadastro da unidade da rota (origem) para a de destino, que deve estar ativa. Abre um aceite novo.</summary>
public sealed record TransferirAssinanteCommand(Guid UnidadeId, Guid Id, IfMatchDoCadastro IfMatch, Guid UnidadeDeDestinoId) : ICommand<Result<AssinanteDto>>;
