namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Pede o acesso de leitura a um arquivo do recurso da própria pessoa.</summary>
public sealed record ObterAcessoAoArquivoDoRecursoQuery(Guid ProcessoSeletivoId, Guid PrazoId, Guid ArquivoId) : IQuery<Result<AcessoArquivoDoCandidatoDto>>;
