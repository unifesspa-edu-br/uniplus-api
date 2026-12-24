namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// Encontra o resultado preliminar que uma rota aponta por fase, chamada e produto. A fase é a da versão vigente, que é onde o acesso se
/// decide; o resto sai da versão que a chamada fixou, e a retificação posterior não o muda. Não confere acesso: quem chama já autorizou.
/// </summary>
public sealed class LocalizacaoDaChamada(
    ConfiguracaoVigenteDoProcesso vigentes, ChamadasDoProcesso chamadas, IConvocacaoReader convocacoes, TimeProvider relogio)
{
    /// <summary>
    /// Tudo o que não se encontra devolve a mesma recusa, a de quem não tem acesso. A versão que existe e não pôde ser lida é falha
    /// própria, e nunca resultado não encontrado. Os convocados só são lidos depois de o resultado ser encontrado.
    /// </summary>
    public async Task<Result<ChamadaLocalizada>> LocalizarAsync(
        Guid processoId, Guid faseId, Guid chamadaId, Guid produtoId, CancellationToken cancellationToken)
    {
        DateTimeOffset agora = relogio.GetUtcNow();
        Result<string> faseChave = await FaseChaveAsync(processoId, faseId, agora, cancellationToken).ConfigureAwait(false);
        if (faseChave.IsFailure)
        {
            return Result<ChamadaLocalizada>.Failure(faseChave.Error!);
        }

        ChamadasLidas lidas = await chamadas.LerAsync(processoId, agora, cancellationToken).ConfigureAwait(false);

        return lidas.Chamadas.FirstOrDefault(lida => lida.ChamadaId == chamadaId && lida.FaseChave == faseChave.Value) is { } chamada
            ? await ComConvocadosAsync(chamada, lidas.Versoes, produtoId, cancellationToken).ConfigureAwait(false)
            : NaoEncontrado<ChamadaLocalizada>();
    }

    private async Task<Result<string>> FaseChaveAsync(
        Guid processoId, Guid faseId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, agora, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return ConfiguracaoVigenteDoProcesso.EhAusencia(vigente.Error!) ? NaoEncontrado<string>() : Result<string>.Failure(vigente.Error!);
        }

        return vigente.Value!.Configuracao.Cronograma.CronogramaFases.FirstOrDefault(fase => fase.Id == faseId) is { } daRota
            ? Result<string>.Success(daRota.Chave.Valor)
            : NaoEncontrado<string>();
    }

    private async Task<Result<ChamadaLocalizada>> ComConvocadosAsync(
        ChamadaPublicadaView chamada, VersoesDoProcessoLidas versoes, Guid produtoId, CancellationToken cancellationToken)
    {
        VersaoConfiguracao fixada = versoes.Fixada(chamada.VersaoConfiguracaoId);
        Result<EnvelopeReidratado> lida = versoes.Ler(fixada);
        if (lida.IsFailure)
        {
            return Result<ChamadaLocalizada>.Failure(lida.Error!);
        }

        return Produto(lida.Value!, chamada.FaseChave, produtoId) is { } produto
            ? Result<ChamadaLocalizada>.Success(new(chamada, new VersaoDaChamada(fixada, lida.Value!), produto,
                await convocacoes.DaChamadaAsync(chamada.ChamadaId, cancellationToken).ConfigureAwait(false)))
            : NaoEncontrado<ChamadaLocalizada>();
    }

    private static PreliminarConsolidado? Produto(EnvelopeReidratado lida, string faseChave, Guid produtoId) =>
        PreliminaresConsolidados.DaFaseDaChamada(lida.Configuracao, faseChave).FirstOrDefault(item => item.ItemId == produtoId);

    private static Result<T> NaoEncontrado<T>() => Result<T>.Failure(ResultadoDaChamadaErrors.NaoEncontrado());
}
