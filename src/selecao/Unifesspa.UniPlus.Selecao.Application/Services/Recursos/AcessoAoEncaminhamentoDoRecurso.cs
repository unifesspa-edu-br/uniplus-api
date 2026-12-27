namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O resultado do acesso e, quando permitido, o julgamento localizado.</summary>
public sealed record AcessoAoJulgamentoSemBanca(ResultadoDoAcesso Resultado, JulgamentoSobAcesso? Julgamento);

/// <summary>O julgamento e a unidade que cuida das bancas do lugar.</summary>
public sealed record JulgamentoSobAcesso(Guid ProcessoSeletivoId, Guid JulgamentoId, UnidadeDaFase Unidade);

/// <summary>Decide o acesso pelo endereço do julgamento e pela configuração vigente.</summary>
public sealed class AcessoAoEncaminhamentoDoRecurso(
    IJulgamentosDeRecurso julgamentos, ConfiguracaoVigenteDoProcesso versoes, TimeProvider relogio)
{
    public async Task<AcessoAoJulgamentoSemBanca> DecidirAsync(
        IVerificadorDeAcesso verificador, (Guid ProcessoId, Guid JulgamentoId) rota, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        EnderecoDoJulgamento? endereco = await julgamentos.ObterEnderecoAsync(rota.ProcessoId, rota.JulgamentoId, cancellationToken)
            .ConfigureAwait(false);
        if (endereco is null) { return new(ResultadoDoAcesso.Negado, null); }
        UnidadeDaFase? unidade = await UnidadeVigenteAsync(endereco, cancellationToken).ConfigureAwait(false);
        if (unidade is null) { return new(ResultadoDoAcesso.Negado, null); }
        ResultadoDoAcesso resultado = await verificador.ExigirAsync(PermissaoSelecao.BancasIndicar.Requisito,
            AcessoAoProcesso.ResourceDaIndicacaoDeBanca(unidade, rota.ProcessoId), cancellationToken).ConfigureAwait(false);
        return new(resultado, resultado is ResultadoDoAcesso.Permitido ? new(rota.ProcessoId, rota.JulgamentoId, unidade) : null);
    }

    private async Task<UnidadeDaFase?> UnidadeVigenteAsync(EnderecoDoJulgamento endereco, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await versoes.LerAsync(endereco.ProcessoSeletivoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return ConfiguracaoVigenteDoProcesso.EhAusencia(vigente.Error!)
                ? null : throw ConfiguracaoVigenteDoProcesso.FalhaDeLeitura(vigente.Error!);
        }
        return UnidadeDoLugar(vigente.Value!.Configuracao, endereco.Lugar);
    }

    internal static UnidadeDaFase? UnidadeDoLugar(ConfiguracaoPublicada configuracao, LugarDaDecisao lugar)
    {
        EtapaProcesso? etapa = configuracao.Avaliacao.Etapas.FirstOrDefault(item => item.Id == lugar.EtapaProcessoId);
        if (lugar.EtapaProcessoId is not null && etapa is null) { return null; }
        FaseCronograma? fase = configuracao.Cronograma.CronogramaFases.FirstOrDefault(item => etapa is null
            ? item.TipoFaseOrigemId == lugar.TipoFaseOrigemId : string.Equals(item.Codigo, etapa.FaseCodigo, StringComparison.Ordinal));
        return fase is null ? null : UnidadeQueCuidaDasBancas.Da(fase.Id, fase.UnidadeResponsavel?.OrigemId, etapa?.UnidadeDasBancas?.OrigemId);
    }
}
