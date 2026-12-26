namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

/// <summary>Registra a presença ou a falta de pessoas de uma sessão da banca, ou corrige o que já se registrou.</summary>
/// <param name="Sessao">A sessão, o acesso de quem registra e a versão dela que essa pessoa leu.</param>
/// <param name="Registros">Um registro por pessoa; nulo quando o pedido não os traz.</param>
/// <param name="JustificativaDaCorrecao">Por que os registros já feitos são corrigidos; nula quando nenhum é.</param>
public sealed record RegistrarPresencasCommand(SessaoAAlterar Sessao, IReadOnlyList<PresencaInformada>? Registros, string? JustificativaDaCorrecao)
    : ICommand<Result<SessaoDaBancaGravadaDto>>
{
    public override string ToString() => nameof(RegistrarPresencasCommand);
}

/// <summary>A presença ou a falta de uma pessoa, como o pedido a traz.</summary>
public sealed record PresencaInformada(Guid? ParticipacaoId, string? Situacao, Guid? MotivoId)
{
    public override string ToString() => nameof(PresencaInformada);
}
