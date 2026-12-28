namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record LugarAlcancado(LugarDaDecisao Lugar, UnidadeDaFase Unidade, Guid FaseId, string FaseNome, string? EtapaNome);

public sealed record FaseComRecursosSemBanca(Guid ProcessoSeletivoId, Guid FaseId, IReadOnlyList<LugarAlcancado> Lugares);

public sealed record AcessoAosRecursosDaFase(ResultadoDoAcesso Resultado, FaseComRecursosSemBanca? Fase);

public sealed class AcessoAosRecursosSemBanca(ConfiguracaoVigenteDoProcesso versoes, TimeProvider relogio)
{
    public async Task<AcessoAosRecursosDaFase> DecidirAsync(
        IVerificadorDeAcesso verificador, (Guid ProcessoId, Guid FaseId) rota, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ConfiguracaoPublicada? configuracao = await LerConfiguracaoAsync(rota.ProcessoId, cancellationToken).ConfigureAwait(false);
        FaseCronograma? fase = configuracao?.Cronograma.CronogramaFases.FirstOrDefault(item => item.Id == rota.FaseId);
        if (fase is null) return new(ResultadoDoAcesso.Negado, null);
        List<LugarAlcancado> lugares = LugaresDaFase(configuracao!, fase);
        if (lugares.Count == 0) return new(ResultadoDoAcesso.Negado, null);
        Dictionary<UnidadeDaFase, DecisaoDeAcesso> decisoes = await AcessoPorUnidade.DecidirAsync(
            verificador, [.. lugares.Select(static item => item.Unidade).Distinct()], PermissaoSelecao.BancasIndicar,
            unidade => AcessoAoProcesso.ResourceDaIndicacaoDeBanca(unidade, rota.ProcessoId), cancellationToken).ConfigureAwait(false);
        ResultadoDoAcesso resultado = AcessoPorUnidade.Desfecho([.. decisoes.Values]);
        return new(resultado, resultado is ResultadoDoAcesso.Permitido
            ? new(rota.ProcessoId, rota.FaseId, [.. lugares.Where(item => decisoes[item.Unidade] is DecisaoPermitida)]) : null);
    }

    private async Task<ConfiguracaoPublicada?> LerConfiguracaoAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await versoes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return ConfiguracaoVigenteDoProcesso.EhAusencia(vigente.Error!)
                ? null : throw ConfiguracaoVigenteDoProcesso.FalhaDeLeitura(vigente.Error!);
        }
        return vigente.Value!.Configuracao;
    }

    private static List<LugarAlcancado> LugaresDaFase(ConfiguracaoPublicada configuracao, FaseCronograma fase)
    {
        List<LugarAlcancado> lugares = [];
        Adicionar(lugares, configuracao, LugarDaDecisao.DaFase(fase.TipoFaseOrigemId), fase, null);
        foreach (EtapaProcesso etapa in configuracao.Avaliacao.Etapas.Where(item => string.Equals(item.FaseCodigo, fase.Codigo, StringComparison.Ordinal)))
        {
            Adicionar(lugares, configuracao, LugarDaDecisao.DaEtapa(etapa.Id), fase, etapa.Nome);
        }
        return lugares;
    }

    private static void Adicionar(List<LugarAlcancado> lugares, ConfiguracaoPublicada configuracao,
        LugarDaDecisao lugar, FaseCronograma fase, string? etapaNome)
    {
        UnidadeDaFase? unidade = AcessoAoEncaminhamentoDoRecurso.UnidadeDoLugar(configuracao, lugar);
        if (unidade is not null) lugares.Add(new(lugar, unidade, fase.Id, fase.TipoFaseNome, etapaNome));
    }
}
