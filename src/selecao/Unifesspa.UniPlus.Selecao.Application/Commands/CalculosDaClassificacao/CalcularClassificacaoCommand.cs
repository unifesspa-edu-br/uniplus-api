namespace Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Calcula a classificação do processo para um item do edital.</summary>
/// <param name="Item">O item em que o acesso foi decidido, com a versão publicada em que ele foi lido.</param>
public sealed record CalcularClassificacaoCommand(Guid ProcessoSeletivoId, ItemDaClassificacao Item) : ICommand<Result<RegistroDaClassificacao>>;
