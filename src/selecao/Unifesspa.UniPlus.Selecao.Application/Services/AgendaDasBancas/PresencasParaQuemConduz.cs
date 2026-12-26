namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>As presenças de uma página da agenda, para quem as pode registrar.</summary>
/// <param name="PorParticipacao">O registro que vale em cada participação; a que não tem nenhum não aparece.</param>
/// <param name="ChamadasComResultado">As chamadas que já têm resultado publicado, em que não se registra mais presença.</param>
internal sealed record PresencasDaPagina(
    IReadOnlyDictionary<Guid, PresencaNaSessaoDto> PorParticipacao, IReadOnlySet<Guid> ChamadasComResultado)
{
    public override string ToString() => nameof(PresencasDaPagina);
}

/// <summary>Lê as presenças das pessoas da agenda para quem as pode registrar.</summary>
/// <remarks>Quem chama já decidiu a permissão e já registrou o acesso às inscrições (<see cref="LeituraDasPessoasDaPagina"/>).</remarks>
public sealed class PresencasParaQuemConduz(
    IAgendaDasBancasReader reader, LeituraDaSituacaoDaBanca situacoes, MotivosDaFaltaNaChamada motivos)
{
    internal async Task<PresencasDaPagina> LerAsync(AcessoAAgendaDasBancas acesso, Guid processoId, IReadOnlyList<SessaoNaAgenda> sessoes,
        DateTimeOffset agora, CancellationToken cancellationToken) =>
        new(await PorParticipacaoAsync(acesso, processoId, sessoes, cancellationToken).ConfigureAwait(false),
            await ChamadasComResultadoAsync(acesso, processoId, sessoes, agora, cancellationToken).ConfigureAwait(false));

    private async Task<IReadOnlyDictionary<Guid, PresencaNaSessaoDto>> PorParticipacaoAsync(
        AcessoAAgendaDasBancas acesso, Guid processoId, IReadOnlyList<SessaoNaAgenda> sessoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Guid> versoes = sessoes.SelectMany(static item => item.Vigentes, static (item, vigente) => (vigente.ParticipacaoId, item.Sessao.VersaoConfiguracaoId))
            .ToDictionary(static par => par.ParticipacaoId, static par => par.VersaoConfiguracaoId);
        IReadOnlyList<PresencaNaAgenda> presencas = versoes.Count == 0 ? []
            : await reader.ListarPresencasAsync(versoes.Keys, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<MotivoParaDecidirDto>> daFalta = await motivos.LerAsync(processoId, acesso.Ato.Vinculos.BancaId,
            presencas.Where(static presenca => presenca.MotivoId is not null).Select(presenca => versoes[presenca.ParticipacaoId]), cancellationToken).ConfigureAwait(false);
        return presencas.ToDictionary(static presenca => presenca.ParticipacaoId, presenca => new PresencaNaSessaoDto(
            CodigoComRotulo<SituacaoDaPresenca>.De(presenca.Situacao),
            presenca.MotivoId is { } motivoId ? Motivo(daFalta[versoes[presenca.ParticipacaoId]], motivoId) : null,
            presenca.RegistradaEm, presenca.Corrigida));
    }

    private static MotivoDaPresencaDto Motivo(IReadOnlyList<MotivoParaDecidirDto> daVersao, Guid motivoId)
    {
        MotivoParaDecidirDto motivo = daVersao.FirstOrDefault(motivo => motivo.MotivoDeDecisaoId == motivoId)
            ?? throw new InvalidOperationException("Um registro da banca não corresponde à versão do edital que a chamada segue.");
        return new(motivo.MotivoDeDecisaoId, motivo.Descricao);
    }

    /// <exception cref="InvalidOperationException">Não se conseguiu ler se o resultado de uma das chamadas foi publicado.</exception>
    private async Task<IReadOnlySet<Guid>> ChamadasComResultadoAsync(AcessoAAgendaDasBancas acesso, Guid processoId,
        IReadOnlyList<SessaoNaAgenda> sessoes, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Guid[] chamadaIds = [.. sessoes.Select(static item => item.Sessao.ChamadaId).Distinct()];
        Result<IReadOnlySet<Guid>> comResultado = await situacoes
            .LerChamadasComResultadoAsync(acesso.Ato, processoId, chamadaIds, agora, cancellationToken).ConfigureAwait(false);
        return comResultado.IsSuccess ? comResultado.Value!
            : throw new InvalidOperationException($"A situação da banca na chamada não pôde ser lida ({comResultado.Error!.Code}).");
    }
}
