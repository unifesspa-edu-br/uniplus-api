namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Abstractions;

using Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ValueObjects;

using Services;
using Services.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O que a versão vigente informa ao painel de conformidade: a classificação dos tipos de ato e as exigências que congelou, as
/// fases do cronograma, ou a falha do codec, e o número da versão que nasceria agora.
/// </summary>
internal sealed record VersaoPublicadaNoPainel(
    IReadOnlyDictionary<string, TipoDeAtoCongelado> TiposCongelados,
    CongeladoNaVersaoVigente? CongeladoNaVersao,
    DomainError? Falha,
    int NumeroDaVersaoQueNasce,
    IReadOnlyCollection<FaseCronograma>? Fases,
    HistoricoDasVersoesPublicadas Historico)
{
    internal ConfiguracaoPublicada? Configuracao { get; init; }

    internal VersaoConfiguracao? Versao { get; init; }

    /// <summary>O painel de quem ainda não tem versão publicada: nada congelado, nenhuma falha, e a versão que nasce é a de abertura.</summary>
    internal static VersaoPublicadaNoPainel Nenhuma =>
        new(new Dictionary<string, TipoDeAtoCongelado>(StringComparer.Ordinal), null, null, VersaoConfiguracao.NumeroDaAbertura, null, HistoricoDasVersoesPublicadas.AntesDaPrimeiraPublicacao);
}

/// <summary>
/// Lê a versão publicada vigente como o painel a mostra: o que ela congelou e as fases do cronograma dela.
/// </summary>
public sealed class LeituraDaVersaoPublicadaDoPainel(
    IProcessoSeletivoRepository processoSeletivoRepository,
    IRegistroCodecsEnvelope registroCodecs,
    LeituraDasVersoesPublicadas historico,
    LeituraDosDadosDaExecucao dadosDaExecucao)
{
    // Como a retificação, o checklist trata o tipo que a versão vigente já congelou pela classificação congelada; só o
    // processo ainda não publicado, ou o tipo novo, lê o catálogo de hoje. Uma versão que o codec não lê é recusada pela
    // própria retificação, e o checklist mostra essa recusa como pendência em vez de avaliar os tipos pelo catálogo de
    // hoje e parecer conforme.
    internal async Task<VersaoPublicadaNoPainel> LerAsync(Guid processoId, CancellationToken cancellationToken)
    {
        VersaoConfiguracao? versaoAtual = await processoSeletivoRepository.ObterVersaoAtualAsync(processoId, cancellationToken).ConfigureAwait(false);

        if (versaoAtual is null)
        {
            return VersaoPublicadaNoPainel.Nenhuma;
        }

        VersaoPublicadaNoPainel publicada = Reidratar(versaoAtual);
        Result<DadosDasVersoesPublicadas?> dados = await historico.LerAsync(processoId, cancellationToken).ConfigureAwait(false);
        return publicada with { Historico = dados.IsFailure ? HistoricoDasVersoesPublicadas.Ilegivel(dados.Error!) : HistoricoDasVersoesPublicadas.Lido(dados.Value) };
    }

    internal async Task<DeclaracoesAusentesEmFasesProtegidas> LerAusenciasAsync(Guid processoId, VersaoPublicadaNoPainel publicada, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (publicada.Configuracao is not { } configuracao || publicada.Versao is not { } versao)
            return DeclaracoesAusentesEmFasesProtegidas.Nenhuma();
        DateTimeOffset instante = versao.VigenciaDaSucessora(agora);
        DadosDaExecucao dados = await dadosDaExecucao.LerAsync(processoId, configuracao, instante, [], cancellationToken).ConfigureAwait(false);
        AndamentoDasFases andamento = new(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas, dados);
        return DeclaracoesAusentesEmFasesProtegidas.DaVersao(configuracao.Cronograma, configuracao.Avaliacao, andamento);
    }

    private VersaoPublicadaNoPainel Reidratar(VersaoConfiguracao versaoAtual)
    {
        Result<EnvelopeReidratado> envelope = registroCodecs.Reidratar(versaoAtual);
        Result<IReadOnlyDictionary<string, TipoDeAtoCongelado>> congelados = CongelamentoDosTiposDeAto.DoEnvelope(envelope);

        return new(
            congelados.IsSuccess ? congelados.Value! : new Dictionary<string, TipoDeAtoCongelado>(StringComparer.Ordinal),
            ProtecaoVigenteDasExigenciasDoProcesso.DoEnvelope(envelope),
            congelados.Error,
            VersaoConfiguracao.NumeroDaSucessora(versaoAtual.NumeroVersao),
            envelope.IsSuccess ? envelope.Value!.Configuracao.Cronograma.CronogramaFases : null,
            HistoricoDasVersoesPublicadas.AntesDaPrimeiraPublicacao)
        { Configuracao = envelope.IsSuccess ? envelope.Value!.Configuracao : null, Versao = versaoAtual };
    }
}
