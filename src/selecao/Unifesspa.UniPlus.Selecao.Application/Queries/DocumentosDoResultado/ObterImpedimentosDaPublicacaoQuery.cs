namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>O que impede publicar o resultado de um item do edital que decide a classificação.</summary>
/// <param name="Item">O item em que o acesso foi decidido: a consulta lê a mesma versão publicada.</param>
public sealed record ObterImpedimentosDaPublicacaoQuery(Guid ProcessoSeletivoId, ItemDaClassificacao Item)
    : IQuery<Result<ImpedimentosDaPublicacaoDoResultadoDto>>;
