namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed record CadastrarPortariaCommand(Guid ProcessoId, DadosDaPortaria Dados) : ICommand<Result<PortariaCadastradaDto>>;
