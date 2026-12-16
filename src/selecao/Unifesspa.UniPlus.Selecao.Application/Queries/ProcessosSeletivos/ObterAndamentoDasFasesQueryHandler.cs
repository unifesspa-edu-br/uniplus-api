namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Consulta as fases publicadas e os dados da execução no mesmo instante.</summary>
public sealed class ObterAndamentoDasFasesQueryHandler(
    ConfiguracaoVigenteDoProcesso configuracoes, LeituraDosDadosDaExecucao leitura, TimeProvider relogio)
{
    public async Task<Result<AndamentoFasesDto>> Handle(ObterAndamentoDasFasesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        DateTimeOffset instante = relogio.GetUtcNow();
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(query.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
            return Result<AndamentoFasesDto>.Failure(vigente.Error!);
        ConfiguracaoPublicada configuracao = vigente.Value!.Configuracao;
        DadosDaExecucao dados = await leitura.LerAsync(query.ProcessoSeletivoId, configuracao, instante, [], cancellationToken).ConfigureAwait(false);
        return Result<AndamentoFasesDto>.Success(Projetar(vigente.Value, dados));
    }

    private static AndamentoFasesDto Projetar(ConfiguracaoVigente vigente, DadosDaExecucao dados)
    {
        ConfiguracaoPublicada configuracao = vigente.Configuracao;
        AndamentoDasFases andamento = new(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas, dados);
        return new(vigente.NumeroDaVersao, [.. OrdemDaConfiguracao.Fases(configuracao.Cronograma.CronogramaFases)
            .Select(fase => new AndamentoDaFaseDto(fase.Chave.Valor, fase.Codigo, CodigoComRotulo<AndamentoDaFase>.De(andamento.Da(fase))))]);
    }
}
