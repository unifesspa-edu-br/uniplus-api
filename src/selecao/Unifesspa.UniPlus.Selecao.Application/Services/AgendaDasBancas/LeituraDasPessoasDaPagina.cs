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
    public override string ToString() => nameof(PessoasDaPagina);
}

/// <summary>
/// Decide o que a página mostra das pessoas, registra um acesso por inscrição mostrada e só então lê o nome, a presença e o que se pode
/// remarcar. O que quem consulta não pode ver nem é lido.
/// </summary>
/// <remarks>Sem o registro gravado, nada é lido nem entregue (ADR-0153).</remarks>
public sealed class LeituraDasPessoasDaPagina(IVerificadorDeAcesso verificador, AcessoAsInscricoesExibidas exibidas,
    IIdentificacaoDasInscricoes identificacao, PresencasParaQuemConduz presencas, IAgendaDasBancasReader reader)
{
    internal async Task<PessoasDaPagina> RegistrarELerAsync(AcessoAAgendaDasBancas acesso, Guid processoId, IReadOnlyList<SessaoNaAgenda> sessoes,
        DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ParticipacaoNaSessao[] vigentes = [.. sessoes.SelectMany(static item => item.Vigentes)];
        Guid[] inscricoes = [.. vigentes.Select(static vigente => vigente.InscricaoId).Distinct()];
        DecisaoPermitida? daPresenca = await DecidirAsync(acesso, processoId, PermissaoSelecao.SessoesDaBancaRegistrarPresenca, cancellationToken).ConfigureAwait(false);

        // Um registro por inscrição, pela decisão do dado mais protegido que a linha mostra: a presença é dado sensível, e o nome, identificador.
        await exibidas.RegistrarAsync(daPresenca ?? acesso.DecisaoDaLeitura, inscricoes, cancellationToken).ConfigureAwait(false);
        return new(
            await NomesAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false),
            await reader.LerNumerosAsync(inscricoes, cancellationToken).ConfigureAwait(false),
            daPresenca is null ? null : await presencas.LerAsync(acesso, processoId, sessoes, agora, cancellationToken).ConfigureAwait(false),
            acesso.PodeAgendar ? await ParaRemarcarAsync(vigentes, cancellationToken).ConfigureAwait(false) : null);
    }

    private async Task<DecisaoPermitida?> DecidirAsync(
        AcessoAAgendaDasBancas acesso, Guid processoId, PermissaoSelecao permissao, CancellationToken cancellationToken) =>
        await PermissaoNaBanca.AvaliarAsync(verificador, acesso.Ato, processoId, permissao.Requisito, cancellationToken).ConfigureAwait(false)
            as DecisaoPermitida;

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
