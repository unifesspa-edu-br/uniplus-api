namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Cadastra uma pessoa para assinar documentos da unidade da rota; a pessoa nasce ativa e com o aceite pendente.</summary>
public sealed record CadastrarAssinanteCommand(Guid UnidadeId, string? Nome, string? Cpf, string? Email, string? Telefone) : ICommand<Result<AssinanteDto>>;
