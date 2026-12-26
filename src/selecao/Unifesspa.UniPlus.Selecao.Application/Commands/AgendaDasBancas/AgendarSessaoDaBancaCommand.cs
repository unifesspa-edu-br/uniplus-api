namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Marca uma sessão da banca com pessoas convocadas de uma chamada, por quem conduz a banca, ou pela unidade quando também está
/// designado à banca ou indica a banca.</summary>
public sealed record AgendarSessaoDaBancaCommand(Guid ProcessoSeletivoId, AcessoAAgendaDasBancas Acesso, Guid? ChamadaId,
    DadosDaSessaoNoPedido Dados, IReadOnlyList<ParticipantePedido>? Participantes, string? MotivoDaRemarcacao = null) : ICommand<Result<SessaoDaBancaGravadaDto>>
{
    public override string ToString() => nameof(AgendarSessaoDaBancaCommand);
}
