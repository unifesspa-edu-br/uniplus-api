namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Um cálculo da classificação de um item do edital, com as quantidades por curso e modalidade.</summary>
/// <param name="Item">O item em que o acesso foi decidido: a consulta lê a mesma versão publicada.</param>
public sealed record ObterCalculoDaClassificacaoQuery(Guid ProcessoSeletivoId, ItemDaClassificacao Item, Guid CalculoId) : IQuery<Result<DetalheDoCalculoDaClassificacaoDto>>;
