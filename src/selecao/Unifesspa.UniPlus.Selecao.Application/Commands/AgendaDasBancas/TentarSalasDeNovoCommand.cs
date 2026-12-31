namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

/// <summary>Tenta novamente o trabalho pendente das salas de uma sessão.</summary>
public sealed record TentarSalasDeNovoCommand(SessaoAAlterar Sessao) : ICommand<Result<SessaoDaBancaGravadaDto>>;
