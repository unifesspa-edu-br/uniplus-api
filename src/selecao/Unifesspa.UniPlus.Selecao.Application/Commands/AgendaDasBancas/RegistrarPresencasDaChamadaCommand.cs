namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>Registra presenças de sessões da mesma banca e chamada.</summary>
public sealed record RegistrarPresencasDaChamadaCommand(Guid ProcessoSeletivoId, AcessoAAgendaDasBancas Acesso, Guid ChamadaId,
    IReadOnlyList<PresencasDaSessaoInformadas>? Sessoes, string? JustificativaDaCorrecao) : ICommand<Result<IReadOnlyList<SessaoDaBancaGravadaDto>>>
{
    public override string ToString() => nameof(RegistrarPresencasDaChamadaCommand);
}

/// <summary>A versão lida da sessão e os registros que se quer fazer nela.</summary>
public sealed record PresencasDaSessaoInformadas(Guid? SessaoId, int? VersaoDaSessao, IReadOnlyList<PresencaInformada>? Registros)
{
    public override string ToString() => nameof(PresencasDaSessaoInformadas);
}
