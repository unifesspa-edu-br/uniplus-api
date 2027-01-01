namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// Encontra o resultado preliminar que uma rota aponta por fase, chamada e produto. A fase é a da versão vigente, que é onde o acesso se
/// decide; o resto sai da versão que a chamada fixou, e a retificação posterior não o muda. Não confere acesso: quem chama já autorizou.
/// </summary>
public sealed class LocalizacaoDaChamada(
    ConfiguracaoVigenteDoProcesso vigentes, ChamadasDoProcesso chamadas, IConvocacaoReader convocacoes)
{
    /// <summary>
    /// Tudo o que não se encontra devolve a mesma recusa, a de quem não tem acesso. A versão que existe e não pôde ser lida é falha
    /// própria, e nunca resultado não encontrado. Os convocados só são lidos depois de o resultado ser encontrado.
    /// </summary>
    internal Task<Result<ChamadaLocalizada>> LocalizarAsync(
        Guid processoId, Guid faseId, Guid chamadaId, Guid produtoId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        LocalizarAsync(processoId, faseId, chamadaId, instante,
            (chamada, origem, token) => ComConvocadosAsync(chamada, origem, produtoId, Produto,
                static (ch, versao, produto, convocados, consulta) => new ChamadaLocalizada(ch, versao, produto, convocados, consulta), token), cancellationToken);

    /// <summary>Localiza o definitivo da chamada e os preliminares que ele reúne.</summary>
    internal Task<Result<ChamadaDoDefinitivoLocalizada>> LocalizarDefinitivoAsync(
        Guid processoId, Guid faseId, Guid chamadaId, Guid produtoId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        LocalizarAsync(processoId, faseId, chamadaId, instante,
            (chamada, origem, token) => ComConvocadosAsync(chamada, origem, produtoId,
                static (lida, chave, id) => PreliminaresConsolidados.DefinitivoDaFaseDaChamada(lida.Configuracao, chave, id),
                static (ch, versao, produto, convocados, consulta) => new ChamadaDoDefinitivoLocalizada(ch, versao, produto, convocados, consulta), token), cancellationToken);

    /// <summary>Localiza o resultado preliminar da chamada pelo item do edital, sem fase na rota: a fase vem da vigente pela chave.</summary>
    internal async Task<Result<ChamadaLocalizada>> LocalizarPeloItemAsync(
        Guid processoId, Guid chamadaId, string itemDoEdital, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ChamadasLidas lidas = await chamadas.LerAsync(processoId, instante, cancellationToken).ConfigureAwait(false);
        if (lidas.Chamadas.FirstOrDefault(publicada => publicada.ChamadaId == chamadaId) is not { } chamada)
            return NaoEncontrado<ChamadaLocalizada>();
        Result<OrigemDaConsulta> origem = await OrigemPeloItemAsync(processoId, chamada, lidas, instante, cancellationToken).ConfigureAwait(false);
        return origem.IsFailure ? Result<ChamadaLocalizada>.Failure(origem.Error!)
            : await ComConvocadosAsync(chamada, origem.Value!, Guid.Empty, SelecionarPeloItem(itemDoEdital),
                static (ch, versao, produto, convocados, consulta) => new ChamadaLocalizada(ch, versao, produto, convocados, consulta),
                cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<OrigemDaConsulta>> OrigemPeloItemAsync(
        Guid processoId, ChamadaPublicadaView chamada, ChamadasLidas lidas, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
            return ConfiguracaoVigenteDoProcesso.EhAusencia(vigente.Error!)
                ? NaoEncontrado<OrigemDaConsulta>() : Result<OrigemDaConsulta>.Failure(vigente.Error!);
        if (vigente.Value!.Configuracao.Cronograma.CronogramaFases.FirstOrDefault(fase => fase.Chave.Valor == chamada.FaseChave)
            is not { UnidadeResponsavel: { } unidade } daChamada) return NaoEncontrado<OrigemDaConsulta>();
        return Result<OrigemDaConsulta>.Success(new(processoId, new(daChamada.Id, unidade.OrigemId), unidade.Sigla,
            vigente.Value.NumeroDaVersao, lidas.Versoes, instante, daChamada.Inicio));
    }

    private static Func<EnvelopeReidratado, string, Guid, PreliminarConsolidado?> SelecionarPeloItem(string itemDoEdital) =>
        (lida, chave, _) => PreliminaresConsolidados.DaFaseDaChamada(lida.Configuracao, chave)
            .FirstOrDefault(item => new ItemDoResultado(lida, item).Identidade.Chave == itemDoEdital);

    private async Task<Result<TLocalizada>> LocalizarAsync<TLocalizada>(
        Guid processoId, Guid faseId, Guid chamadaId, DateTimeOffset instante,
        Func<ChamadaPublicadaView, OrigemDaConsulta, CancellationToken, Task<Result<TLocalizada>>> concluir,
        CancellationToken cancellationToken)
    {
        Result<FaseNaVigente> fase = await FaseAsync(processoId, faseId, instante, cancellationToken).ConfigureAwait(false);
        if (fase.IsFailure)
        {
            return Result<TLocalizada>.Failure(fase.Error!);
        }

        ChamadasLidas lidas = await chamadas.LerAsync(processoId, instante, cancellationToken).ConfigureAwait(false);
        OrigemDaConsulta origem = new(processoId, fase.Value!.Fase, fase.Value.SiglaDaUnidade, fase.Value.NumeroDaVersao, lidas.Versoes, instante, fase.Value.Inicio);

        return lidas.Chamadas.FirstOrDefault(lida => lida.ChamadaId == chamadaId && lida.FaseChave == fase.Value.Chave) is { } chamada
            ? await concluir(chamada, origem, cancellationToken).ConfigureAwait(false)
            : NaoEncontrado<TLocalizada>();
    }

    private async Task<Result<FaseNaVigente>> FaseAsync(
        Guid processoId, Guid faseId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return ConfiguracaoVigenteDoProcesso.EhAusencia(vigente.Error!) ? NaoEncontrado<FaseNaVigente>() : Result<FaseNaVigente>.Failure(vigente.Error!);
        }

        return vigente.Value!.Configuracao.Cronograma.CronogramaFases.FirstOrDefault(fase => fase.Id == faseId)
            is { UnidadeResponsavel: { } unidade } daRota
            ? Result<FaseNaVigente>.Success(
                new(daRota.Chave.Valor, new UnidadeDaFase(faseId, unidade.OrigemId), unidade.Sigla, vigente.Value.NumeroDaVersao, daRota.Inicio))
            : NaoEncontrado<FaseNaVigente>();
    }

    private async Task<Result<TLocalizada>> ComConvocadosAsync<TProduto, TLocalizada>(
        ChamadaPublicadaView chamada, OrigemDaConsulta origem, Guid produtoId,
        Func<EnvelopeReidratado, string, Guid, TProduto?> selecionar,
        Func<ChamadaPublicadaView, VersaoDaChamada, TProduto, IReadOnlyList<ConvocacaoView>, OrigemDaConsulta, TLocalizada> criar,
        CancellationToken cancellationToken) where TProduto : class
    {
        VersaoConfiguracao fixada = origem.Versoes.Fixada(chamada.VersaoConfiguracaoId);
        Result<EnvelopeReidratado> lida = origem.Versoes.Ler(fixada);
        if (lida.IsFailure)
        {
            return Result<TLocalizada>.Failure(lida.Error!);
        }

        return selecionar(lida.Value!, chamada.FaseChave, produtoId) is { } produto
            ? Result<TLocalizada>.Success(criar(chamada, new VersaoDaChamada(fixada, lida.Value!), produto,
                await convocacoes.DaChamadaAsync(chamada.ChamadaId, cancellationToken).ConfigureAwait(false), origem))
            : NaoEncontrado<TLocalizada>();
    }

    private static PreliminarConsolidado? Produto(EnvelopeReidratado lida, string faseChave, Guid produtoId) =>
        PreliminaresConsolidados.DaFaseDaChamada(lida.Configuracao, faseChave).FirstOrDefault(item => item.ItemId == produtoId);

    private static Result<T> NaoEncontrado<T>() => Result<T>.Failure(ResultadoDaChamadaErrors.NaoEncontrado());

    private sealed record FaseNaVigente(string Chave, UnidadeDaFase Fase, string SiglaDaUnidade, int NumeroDaVersao, DateTimeOffset? Inicio);
}
