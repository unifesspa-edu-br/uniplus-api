namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Interfaces;

using Kernel.Results;

using Microsoft.Extensions.Logging;

using ResultadoDaChamada;

using Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Um envio cujo prazo terminou e o fim que vale para ele.</summary>
public sealed record EnvioAEncerrar(Guid PreenchimentoId, DateTimeOffset Fim);

/// <summary>
/// Os envios feitos pelas convocações de um processo cujo prazo já terminou, cada um com o fim da chamada dele. A chamada que não se
/// consegue ler fica registrada e não impede o encerramento das outras.
/// </summary>
public sealed partial class PrazosAEncerrarDasConvocacoes(ChamadasDoProcesso chamadas, IConvocacaoReader convocacoes,
    IEncerramentoDoPrazoRepository repositorio, ILogger<PrazosAEncerrarDasConvocacoes> logger)
{
    /// <param name="processoId">O processo seletivo.</param>
    /// <param name="agora">O instante da operação; o prazo que termina nele ainda está aberto.</param>
    /// <param name="limitePorFormulario">Quantos envios de cada formulário de cada chamada se devolvem por vez.</param>
    /// <param name="cancellationToken">O token de cancelamento.</param>
    public async Task<IReadOnlyList<EnvioAEncerrar>> ListarAsync(
        Guid processoId, DateTimeOffset agora, int limitePorFormulario, CancellationToken cancellationToken)
    {
        ChamadasLidas lidas = await chamadas.LerAsync(processoId, agora, cancellationToken).ConfigureAwait(false);
        HashSet<(Guid Versao, string Falha)> registradas = [];
        List<EnvioAEncerrar> envios = [];
        foreach (ChamadaPublicadaView chamada in lidas.Chamadas)
        {
            (IReadOnlyList<FormularioDaChamada> vencidos, string? falha) = Vencidos(chamada, lidas.Versoes, agora);
            if (falha is not null && registradas.Add((chamada.VersaoConfiguracaoId, falha)))
                LogNaoLida(logger, processoId, chamada.VersaoConfiguracaoId, falha);
            envios.AddRange(await DaChamadaAsync(new(processoId, chamada.ChamadaId, limitePorFormulario), vencidos, cancellationToken)
                .ConfigureAwait(false));
        }

        return envios;
    }

    private async Task<List<EnvioAEncerrar>> DaChamadaAsync(
        ChamadaAEncerrar chamada, IReadOnlyList<FormularioDaChamada> vencidos, CancellationToken cancellationToken)
    {
        List<EnvioAEncerrar> envios = [];
        IReadOnlyList<ConvocacaoView>? convocados = null;
        foreach (FormularioDaChamada vencido in vencidos)
        {
            string formulario = vencido.Formulario.Codigo.Valor;
            DateTimeOffset fim = vencido.Prazo.Fim!.Value;
            if (!await repositorio.TemEnvioDeConvocacaoAsync(chamada.ProcessoId, formulario, fim, cancellationToken).ConfigureAwait(false)) continue;
            convocados ??= await convocacoes.DaChamadaAsync(chamada.ChamadaId, cancellationToken).ConfigureAwait(false);
            IReadOnlyList<Guid> preenchimentos = await repositorio.ListarPreenchimentosDasConvocacoesAsync(
                chamada.ProcessoId, formulario, [.. convocados.Select(static c => c.Id)], chamada.Limite, cancellationToken).ConfigureAwait(false);
            envios.AddRange(preenchimentos.Select(id => new EnvioAEncerrar(id, fim)));
        }

        return envios;
    }

    // O documento congelado que não se lê chega como recusa, e a versão ou a fase que falta, como exceção.
    private static (IReadOnlyList<FormularioDaChamada> Formularios, string? Falha) Vencidos(
        ChamadaPublicadaView chamada, VersoesDoProcessoLidas versoes, DateTimeOffset agora)
    {
        try
        {
            Result<FormulariosDaChamada> pedidos = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada), versoes);
            return pedidos.IsFailure
                ? ([], pedidos.Error!.Code)
                : ([.. pedidos.Value!.Formularios.Where(f => f.Prazo.Fim < agora)], null);
        }
        catch (InvalidOperationException ex)
        {
            return ([], ex.Message);
        }
    }

    private sealed record ChamadaAEncerrar(Guid ProcessoId, Guid ChamadaId, int Limite);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Há chamada do processo {ProcessoSeletivoId} com os prazos não lidos na versão {VersaoConfiguracaoId}: {Motivo}. "
            + "Os envios dela serão conferidos de novo na próxima execução.")]
    private static partial void LogNaoLida(ILogger logger, Guid processoSeletivoId, Guid versaoConfiguracaoId, string motivo);
}
