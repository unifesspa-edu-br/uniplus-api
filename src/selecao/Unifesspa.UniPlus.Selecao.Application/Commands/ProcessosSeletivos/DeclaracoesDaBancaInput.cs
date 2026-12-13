namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Enums;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Como a banca fará a sessão. <paramref name="Local"/> vale para a sessão presencial e
/// <paramref name="EnderecoInstitucional"/> (HTTPS) para a videoconferência; cada forma aceita só o dado dela.
/// </summary>
public sealed record SessaoDaBancaInput(
    [property: AceitaCodigosDe<FormaDaSessao>] string? Forma = null,
    string? Local = null,
    string? EnderecoInstitucional = null);

/// <summary>A declaração de participação da banca. Sem <paramref name="Liberacao"/>, a banca não declara o momento da liberação.</summary>
public sealed record DeclaracaoDeParticipacaoInput(LiberacaoDaDeclaracaoInput? Liberacao = null);

/// <summary>
/// Quando a declaração de participação é liberada: um instante em UTC. O marco de liberação ainda não é reconhecido:
/// qualquer valor em <paramref name="Marco"/> é recusado.
/// </summary>
public sealed record LiberacaoDaDeclaracaoInput(DateTimeOffset? Data = null, string? Marco = null);

/// <summary>Confere a sessão e a liberação que o pedido declara na banca, juntando as recusas.</summary>
internal static class ConferenciaDasDeclaracoesDaBanca
{
    internal static Result<SessaoELiberacaoDaBanca> Conferir(SessaoDaBancaInput? sessao, DeclaracaoDeParticipacaoInput? declaracao, string banca) =>
        SessaoELiberacaoDaBanca.Criar(
            sessao is null ? null : new SessaoDeclarada(sessao.Forma, sessao.Local, sessao.EnderecoInstitucional),
            declaracao?.Liberacao is { } liberacao ? new LiberacaoDeclarada(liberacao.Data, liberacao.Marco) : null,
            banca);
}
