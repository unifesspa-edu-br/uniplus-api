namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

/// <summary>Presenças a registrar nas sessões de uma chamada.</summary>
public sealed record RegistrarPresencasDaChamadaRequest(
    [property: ObrigatorioNoContrato] IReadOnlyList<PresencasDaSessaoRequest>? Sessoes,
    string? JustificativaDaCorrecao = null)
{
    public override string ToString() => nameof(RegistrarPresencasDaChamadaRequest);

    internal IReadOnlyList<PresencasDaSessaoInformadas>? ParaOComando() => Sessoes is null ? null :
        [.. Sessoes.Select(static (PresencasDaSessaoRequest? sessao) => new PresencasDaSessaoInformadas(
            sessao?.SessaoId, sessao?.VersaoDaSessao, RegistrarPresencasRequest.Converter(sessao?.Registros)))];
}

/// <summary>Versão da sessão e presenças a registrar.</summary>
public sealed record PresencasDaSessaoRequest(
    [property: ObrigatorioNoContrato] Guid? SessaoId,
    [property: ObrigatorioNoContrato] int? VersaoDaSessao,
    [property: ObrigatorioNoContrato] IReadOnlyList<PresencaNaSessaoRequest>? Registros)
{
    public override string ToString() => nameof(PresencasDaSessaoRequest);
}
