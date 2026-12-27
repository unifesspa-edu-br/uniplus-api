namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O endereço temporário de um arquivo reenviado no recurso, para a banca que o reexamina.</summary>
public sealed record ObterAcessoAoArquivoDoReexameQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid RecursoId,
    Guid ArquivoId, FormaDeEntregaDoArquivo Forma) : IQuery<Result<AcessoArquivoDoCandidatoDto>>;
