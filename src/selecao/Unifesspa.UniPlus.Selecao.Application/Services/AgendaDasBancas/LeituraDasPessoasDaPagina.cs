namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O que uma página da agenda mostra das pessoas, conforme o que quem consulta pode ver.</summary>
/// <param name="Nomes">O nome de exibição por inscrição.</param>
/// <param name="Numeros">O número de cada inscrição.</param>
/// <param name="Presencas">As presenças, ou nulas quando quem consulta não as pode registrar.</param>
/// <param name="ParaRemarcar">O que o registro da banca permite, para as participações que o têm, ou nulo quando quem consulta não pode agendar.</param>
internal sealed record PessoasDaPagina(
    IReadOnlyDictionary<Guid, string> Nomes, IReadOnlyDictionary<Guid, string> Numeros,
    PresencasDaPagina? Presencas, IReadOnlyDictionary<Guid, SituacaoParaRemarcar>? ParaRemarcar)
{
    internal IReadOnlyDictionary<Guid, DadosDaOfertaNaAgenda> Ofertas { get; init; } = new Dictionary<Guid, DadosDaOfertaNaAgenda>();
    internal IReadOnlyDictionary<Guid, GmailDaConvocacao> Gmails { get; init; } = new Dictionary<Guid, GmailDaConvocacao>();
    public override string ToString() => nameof(PessoasDaPagina);
}

/// <summary>
/// Decide o que a página mostra das pessoas, registra um acesso por inscrição mostrada e só então lê o nome, a presença e o que se pode
/// remarcar. O que quem consulta não pode ver nem é lido.
/// </summary>
/// <remarks>Sem o registro gravado, nada é lido nem entregue (ADR-0153).</remarks>
public sealed class LeituraDasPessoasDaPagina(IVerificadorDeAcesso verificador, AcessoAsInscricoesExibidas exibidas,
    IIdentificacaoDasInscricoes identificacao, PresencasParaQuemConduz presencas, IAgendaDasBancasReader reader, OfertasNaAgenda ofertas,
    GmailDasConvocacoes gmail)
{
    internal async Task<PessoasDaPagina> RegistrarELerAsync(AcessoAAgendaDasBancas acesso, Guid processoId, IReadOnlyList<SessaoNaAgenda> sessoes,
        DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ParticipacaoNaSessao[] vigentes = [.. sessoes.SelectMany(static item => item.Vigentes)];
        Guid[] inscricoes = [.. vigentes.Select(static vigente => vigente.InscricaoId).Distinct()];
        DecisaoPermitida? daPresenca = await RegistrarAcessoAsync(acesso, processoId, inscricoes, cancellationToken).ConfigureAwait(false);
        return new PessoasDaPagina(
            await NomesAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false),
            await reader.LerNumerosAsync(inscricoes, cancellationToken).ConfigureAwait(false),
            daPresenca is null ? null : await presencas.LerAsync(acesso, processoId, sessoes, agora, cancellationToken).ConfigureAwait(false),
            acesso.PodeAgendar ? await ParaRemarcarAsync(vigentes, cancellationToken).ConfigureAwait(false) : null)
        {
            Ofertas = await OfertasAsync(acesso, processoId, vigentes, cancellationToken).ConfigureAwait(false),
            Gmails = await GmailsAsync(acesso, vigentes, cancellationToken).ConfigureAwait(false),
        };
    }

    private async Task<IReadOnlyDictionary<Guid, DadosDaOfertaNaAgenda>> OfertasAsync(
        AcessoAAgendaDasBancas acesso, Guid processoId, ParticipacaoNaSessao[] vigentes, CancellationToken ct) =>
        acesso.PodeAgendar ? await ofertas.LerAsync(processoId, [.. vigentes.Select(static p => p.ConvocacaoId).Distinct()],
            acesso.PodeVerDadosSensiveis, ct).ConfigureAwait(false) : new Dictionary<Guid, DadosDaOfertaNaAgenda>();

    private async Task<IReadOnlyDictionary<Guid, GmailDaConvocacao>> GmailsAsync(
        AcessoAAgendaDasBancas acesso, ParticipacaoNaSessao[] vigentes, CancellationToken ct) =>
        acesso.PodeAgendar ? await gmail.LerAsync([.. vigentes.Select(static p => p.ConvocacaoId).Distinct()], ct).ConfigureAwait(false)
            : new Dictionary<Guid, GmailDaConvocacao>();

    private async Task<DecisaoPermitida?> RegistrarAcessoAsync(
        AcessoAAgendaDasBancas acesso, Guid processoId, Guid[] inscricoes, CancellationToken ct)
    {
        DecisaoPermitida? presenca = await PermissaoNaBanca.AvaliarAsync(verificador, acesso.Ato, processoId,
            PermissaoSelecao.SessoesDaBancaRegistrarPresenca.Requisito, ct).ConfigureAwait(false) as DecisaoPermitida;
        // A presença é dado sensível; o nome é identificador. Registra-se a decisão da classe mais protegida.
        await exibidas.RegistrarAsync(presenca ?? acesso.DecisaoParaRegistro, inscricoes, ct).ConfigureAwait(false);
        return presenca;
    }

    private async Task<IReadOnlyDictionary<Guid, string>> NomesAsync(
        Guid processoId, Guid[] inscricoes, CancellationToken cancellationToken) =>
        inscricoes.Length == 0
            ? new Dictionary<Guid, string>()
            : await identificacao.LerNomesAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false);

    private async Task<IReadOnlyDictionary<Guid, SituacaoParaRemarcar>> ParaRemarcarAsync(
        ParticipacaoNaSessao[] vigentes, CancellationToken cancellationToken) =>
        vigentes.Length == 0
            ? new Dictionary<Guid, SituacaoParaRemarcar>()
            : (await reader.ListarRegistrosDaBancaAsync([.. vigentes.Select(static vigente => vigente.ParticipacaoId)], cancellationToken)
                .ConfigureAwait(false)).ToDictionary(static registro => registro.ParticipacaoId, static registro => registro.ParaRemarcar);
}
