namespace Unifesspa.UniPlus.Selecao.Application.Queries.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Uma página das pessoas de um resultado preliminar da chamada, na ordem do número de inscrição.</summary>
public sealed record ListarPessoasDoResultadoPreliminarQuery(
    Guid ProcessoSeletivoId, Guid FaseId, Guid ChamadaId, Guid ProdutoId, PontoDaPagina Ponto) : IQuery<Result<PaginaDePessoasDoResultadoDto>>;
