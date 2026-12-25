namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O CPF completo da pessoa candidata de um cadastro, a pedido de quem avalia o cadastro ou conduz a banca.</summary>
public sealed record RevelarCpfDoCadastroQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId)
    : IQuery<Result<CampoReveladoDto>>;
