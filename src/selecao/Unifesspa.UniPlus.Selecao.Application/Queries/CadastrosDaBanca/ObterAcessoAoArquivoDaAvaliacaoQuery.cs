namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O endereço temporário de um arquivo que o cadastro aberto mostra, para quem avalia o cadastro ou conduz a banca.</summary>
public sealed record ObterAcessoAoArquivoDaAvaliacaoQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    Guid ArquivoId, FormaDeEntregaDoArquivo Forma) : IQuery<Result<AcessoArquivoDoCandidatoDto>>;
