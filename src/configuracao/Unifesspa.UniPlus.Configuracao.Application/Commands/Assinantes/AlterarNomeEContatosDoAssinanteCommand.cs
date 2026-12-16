namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Altera nome e contatos. Campo omitido (nulo) conserva o valor; quem recusa o nulo informado é a fronteira da API.</summary>
public sealed record AlterarNomeEContatosDoAssinanteCommand(Guid UnidadeId, Guid Id, IfMatchDoCadastro IfMatch, string? Nome, string? Email, string? Telefone) : ICommand<Result<AssinanteDto>>;
