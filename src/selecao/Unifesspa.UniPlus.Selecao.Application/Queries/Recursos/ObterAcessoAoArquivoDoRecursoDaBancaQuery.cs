namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O endereço temporário de um arquivo enviado em um recurso do julgamento, para a banca que o julga.</summary>
public sealed record ObterAcessoAoArquivoDoRecursoDaBancaQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado,
    Guid JulgamentoId, Guid ArquivoId, FormaDeEntregaDoArquivo Forma) : IQuery<Result<AcessoArquivoDoCandidatoDto>>;
