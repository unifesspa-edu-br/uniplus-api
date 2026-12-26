namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using InicioDaAnaliseDaConvocacao = Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros.InicioDaAnaliseDaConvocacao;

/// <summary>
/// Lê o que a chamada permite às sessões da banca. A forma é a que a banca declara na versão que a chamada segue; o fim do envio é lido do
/// Ingresso a cada vez, porque a prorrogação muda a própria chamada.
/// </summary>
public sealed class LeituraDasRegrasDaChamada(IAgendaDasBancasRepository agenda, ConfiguracaoVigenteDoProcesso configuracoes,
    InicioDaAnaliseDaConvocacao inicioDaAnalise)
{
    /// <summary>As regras da chamada, ou nulas quando ela não encaminhou nenhuma convocação à banca.</summary>
    internal async Task<RegrasDaChamada?> LerAsync(BancaNaChamada banca, CancellationToken cancellationToken)
    {
        ChamadaNaBanca? chamada = await agenda.ObterChamadaAsync(banca, cancellationToken).ConfigureAwait(false);
        if (chamada is null)
        {
            return null;
        }

        Guid versaoId = chamada.VersaoConfiguracaoId;
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto
            .VersoesDasChamadasAsync(configuracoes, banca.ProcessoSeletivoId, [versaoId], cancellationToken).ConfigureAwait(false);
        return new(versaoId, BancaComSessoes.FormaDeclarada(versoes[versaoId].Configuracao, banca.BancaId),
            await PrimeiroDiaAsync(banca.ProcessoSeletivoId, banca.ChamadaId, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>O primeiro dia em que a banca pode se reunir com as pessoas da chamada da sessão.</summary>
    /// <exception cref="InvalidOperationException">O prazo de envio da chamada não pôde ser lido.</exception>
    internal Task<PrimeiroDiaPermitido> PrimeiroDiaAsync(SessaoAgendada sessao, CancellationToken cancellationToken) =>
        PrimeiroDiaAsync(sessao.ProcessoSeletivoId, sessao.ChamadaId, cancellationToken);

    /// <summary>O primeiro dia de cada chamada, por identificador, lido uma só vez por chamada.</summary>
    /// <exception cref="InvalidOperationException">O prazo de envio de uma das chamadas não pôde ser lido.</exception>
    internal async Task<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>> PrimeirosDiasAsync(
        Guid processoId, IEnumerable<Guid> chamadaIds, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>> dias = await inicioDaAnalise
            .LerPrimeirosDiasAsync(processoId, [.. chamadaIds], cancellationToken).ConfigureAwait(false);
        return dias.IsSuccess
            ? dias.Value!
            : throw new InvalidOperationException($"O primeiro dia da banca não pôde ser lido ({dias.Error!.Code}).");
    }

    private async Task<PrimeiroDiaPermitido> PrimeiroDiaAsync(Guid processoId, Guid chamadaId, CancellationToken cancellationToken) =>
        (await PrimeirosDiasAsync(processoId, [chamadaId], cancellationToken).ConfigureAwait(false))[chamadaId];
}
