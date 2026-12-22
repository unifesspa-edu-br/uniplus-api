namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

/// <summary>O comprovante de uma versão enviada do recurso.</summary>
public sealed record ObterComprovanteDoRecursoQuery(Guid ProcessoSeletivoId, Guid PrazoId, int Numero) : IQuery<Result<ComprovanteDoRecursoDto>>;
