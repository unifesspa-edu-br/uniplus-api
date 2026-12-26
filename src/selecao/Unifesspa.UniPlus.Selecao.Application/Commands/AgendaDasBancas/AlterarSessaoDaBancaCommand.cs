namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

/// <summary>Muda a data, o horário ou o local de uma sessão da banca.</summary>
public sealed record AlterarSessaoDaBancaCommand(SessaoAAlterar Sessao, DadosDaSessaoNoPedido Dados, string? MotivoDaRemarcacao = null)
    : ICommand<Result<SessaoDaBancaGravadaDto>>
{
    public override string ToString() => nameof(AlterarSessaoDaBancaCommand);
}
