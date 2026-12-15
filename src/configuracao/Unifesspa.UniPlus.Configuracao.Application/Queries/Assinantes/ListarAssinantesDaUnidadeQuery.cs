namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>As pessoas cadastradas na unidade da rota, com o CPF mascarado e sem contatos.</summary>
public sealed record ListarAssinantesDaUnidadeQuery(Guid UnidadeId) : IQuery<Result<IReadOnlyList<AssinanteDto>>>;

/// <summary>O cadastro de uma pessoa da unidade da rota, com o CPF mascarado e sem contatos.</summary>
public sealed record ObterAssinanteQuery(Guid UnidadeId, Guid Id) : IQuery<Result<AssinanteDto>>;

/// <summary>O e-mail e o telefone de uma pessoa da unidade da rota; a leitura fica registrada como acesso a dado pessoal.</summary>
public sealed record LerContatosDoAssinanteQuery(Guid UnidadeId, Guid Id) : IQuery<Result<ContatosDoAssinanteDto>>;

/// <summary>O convite que a pessoa autenticada abre: a referência e o CPF da conta casam na mesma busca.</summary>
public sealed record ConsultarConviteDeAssinanteQuery(Guid Referencia, string? CpfDaConta, string? Emissor, string? CodigoDaConta)
    : IQuery<Result<ConviteDeAssinanteDto>>;
