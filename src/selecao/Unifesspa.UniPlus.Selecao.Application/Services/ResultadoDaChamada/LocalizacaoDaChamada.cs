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
    internal async Task<Result<ChamadaLocalizada>> LocalizarAsync(
        Guid processoId, Guid faseId, Guid chamadaId, Guid produtoId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<FaseNaVigente> fase = await FaseAsync(processoId, faseId, instante, cancellationToken).ConfigureAwait(false);
        if (fase.IsFailure)
        {
            return Result<ChamadaLocalizada>.Failure(fase.Error!);
        }

        ChamadasLidas lidas = await chamadas.LerAsync(processoId, instante, cancellationToken).ConfigureAwait(false);
        OrigemDaConsulta origem = new(processoId, fase.Value!.Fase, fase.Value.SiglaDaUnidade, fase.Value.NumeroDaVersao, lidas.Versoes, instante);

        return lidas.Chamadas.FirstOrDefault(lida => lida.ChamadaId == chamadaId && lida.FaseChave == fase.Value.Chave) is { } chamada
            ? await ComConvocadosAsync(chamada, origem, produtoId, cancellationToken).ConfigureAwait(false)
            : NaoEncontrado<ChamadaLocalizada>();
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
                new(daRota.Chave.Valor, new UnidadeDaFase(faseId, unidade.OrigemId), unidade.Sigla, vigente.Value.NumeroDaVersao))
            : NaoEncontrado<FaseNaVigente>();
    }

    private async Task<Result<ChamadaLocalizada>> ComConvocadosAsync(
        ChamadaPublicadaView chamada, OrigemDaConsulta origem, Guid produtoId, CancellationToken cancellationToken)
    {
        VersaoConfiguracao fixada = origem.Versoes.Fixada(chamada.VersaoConfiguracaoId);
        Result<EnvelopeReidratado> lida = origem.Versoes.Ler(fixada);
        if (lida.IsFailure)
        {
            return Result<ChamadaLocalizada>.Failure(lida.Error!);
        }

        return Produto(lida.Value!, chamada.FaseChave, produtoId) is { } produto
            ? Result<ChamadaLocalizada>.Success(new(chamada, new VersaoDaChamada(fixada, lida.Value!), produto,
                await convocacoes.DaChamadaAsync(chamada.ChamadaId, cancellationToken).ConfigureAwait(false), origem))
            : NaoEncontrado<ChamadaLocalizada>();
    }

    private static PreliminarConsolidado? Produto(EnvelopeReidratado lida, string faseChave, Guid produtoId) =>
        PreliminaresConsolidados.DaFaseDaChamada(lida.Configuracao, faseChave).FirstOrDefault(item => item.ItemId == produtoId);

    private static Result<T> NaoEncontrado<T>() => Result<T>.Failure(ResultadoDaChamadaErrors.NaoEncontrado());

    private sealed record FaseNaVigente(string Chave, UnidadeDaFase Fase, string SiglaDaUnidade, int NumeroDaVersao);
}
