namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Se um item do edital tem cálculo da classificação e se ele ainda serve.</summary>
/// <param name="Item">O item em que o acesso foi decidido: a consulta lê a mesma versão publicada.</param>
public sealed record ObterSituacaoDaClassificacaoQuery(Guid ProcessoSeletivoId, ItemDaClassificacao Item) : IQuery<Result<SituacaoDaClassificacaoDoItemDto>>;
