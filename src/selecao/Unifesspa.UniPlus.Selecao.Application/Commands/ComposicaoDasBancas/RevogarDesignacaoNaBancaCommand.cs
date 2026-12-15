namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record RevogarDesignacaoNaBancaCommand(
    Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId, Guid DesignacaoId) : ICommand<Result>;
