namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>
/// Pede o documento do resultado de um item do edital, gerado do último cálculo da classificação. A resposta é o identificador do documento:
/// o que já existe com os mesmos dados ou um novo, gerado em segundo plano.
/// </summary>
/// <param name="Item">O item do edital com que a permissão foi decidida.</param>
public sealed record PedirDocumentoDoResultadoCommand(Guid ProcessoSeletivoId, ItemDaClassificacao Item) : ICommand<Result<Guid>>;
