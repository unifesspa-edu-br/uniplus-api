namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

internal sealed class DestinosDasConvocacoesNaVersao(
    ConfiguracaoVigenteDoProcesso configuracoes, PassagemDosConvocadosPelosLugares passagem) : IDestinosDasConvocacoes
{
    public async Task<Result<IReadOnlyList<DestinoDaConvocacao>>> CalcularAsync(Guid processoSeletivoId, ChaveLocal fase, Guid versaoConfiguracaoId,
        IReadOnlyList<ConvocacaoAEncaminhar> convocacoes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(convocacoes);
        Result<ConfiguracaoVigente> versao = await configuracoes.LerDaVersaoAsync(processoSeletivoId, versaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (versao.IsFailure) return Result<IReadOnlyList<DestinoDaConvocacao>>.Failure(versao.Error!);
        FaseCronograma? naVersao = versao.Value!.Configuracao.Cronograma.CronogramaFases.FirstOrDefault(item => item.Chave == fase);
        if (naVersao is null) return Result<IReadOnlyList<DestinoDaConvocacao>>.Failure(AcessoAoProcesso.NaoEncontrado());

        IReadOnlyList<LugarQueRecebeConvocados> lugares = LugarQueRecebeConvocados.Da(naVersao, versao.Value!.Configuracao);
        Result<IReadOnlyList<ConvocadoADistribuir>> convocados = await passagem
            .ApurarAsync(processoSeletivoId, versao.Value!.NumeroDaVersao, lugares, convocacoes, cancellationToken).ConfigureAwait(false);
        return convocados.IsFailure
            ? Result<IReadOnlyList<DestinoDaConvocacao>>.Failure(convocados.Error!)
            : Result<IReadOnlyList<DestinoDaConvocacao>>.Success([.. DistribuicaoDosConvocados.Distribuir(lugares, convocados.Value!)
                .Select(static bancas => bancas is null ? DestinoDaConvocacao.SemBanca : DestinoDaConvocacao.Para(bancas))]);
    }
}
