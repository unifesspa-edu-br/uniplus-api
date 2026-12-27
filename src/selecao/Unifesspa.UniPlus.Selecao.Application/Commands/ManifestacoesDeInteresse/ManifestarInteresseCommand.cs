namespace Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>
/// Confirma o interesse do dono do token nas vagas remanescentes da chamada informada (UNI-REQ-0503). Repetir o pedido
/// devolve o comprovante da confirmação já feita nessa chamada.
/// </summary>
public sealed record ManifestarInteresseCommand(Guid ProcessoSeletivoId, int? NumeroDaChamada) : ICommand<Result<ComprovanteDaManifestacaoDto>>;
