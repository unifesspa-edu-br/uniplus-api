namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Um documento da lista do resultado da chamada e a situação da geração dele.</summary>
public sealed record ObterListaDaChamadaQuery(Guid ProcessoSeletivoId, Guid FaseId, Guid ChamadaId, Guid ProdutoId, Guid DocumentoId)
    : IQuery<Result<DocumentoDoResultadoDto>>;
