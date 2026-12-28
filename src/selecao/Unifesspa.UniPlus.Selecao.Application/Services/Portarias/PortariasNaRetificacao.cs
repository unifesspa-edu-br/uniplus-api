namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Na portaria, cada análise é identificada por uma banca da versão publicada. A retificação que muda as análises recusa
/// deixar pessoas sem análise e leva o vínculo à banca que identifica cada uma na versão nova.
/// </summary>
public sealed class PortariasNaRetificacao(
    IPortariaDeDesignacaoRepository portarias, AcessoAsPortarias acesso, IRegistroCodecsEnvelope codecs)
{
    /// <summary>Por banca retirada, os números das portarias que ficariam com pessoas sem análise.</summary>
    internal async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ComPessoasPorBancaAsync(
        Guid processoId, IReadOnlyCollection<Guid> retiradas, CancellationToken cancellationToken)
    {
        IReadOnlyList<PortariaDeDesignacao> lidas = retiradas.Count == 0
            ? []
            : await portarias.ListarAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (lidas.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<string>>();
        }

        IReadOnlyList<AnaliseDoProcesso> atuais = await AtuaisAsync(processoId, cancellationToken).ConfigureAwait(false);
        return SucessaoDasAnalises.SemAsBancas(atuais, retiradas).SemDestino(lidas);
    }

    internal async Task AcompanharAsync(Guid processoId, VersaoConfiguracao versao, CancellationToken cancellationToken)
    {
        IReadOnlyList<PortariaDeDesignacao> lidas = await portarias.ListarAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (lidas.Count == 0)
        {
            return;
        }

        IReadOnlyList<AnaliseDoProcesso> atuais = await AtuaisAsync(processoId, cancellationToken).ConfigureAwait(false);
        SucessaoDasAnalises sucessao = new(atuais, DaVersao(versao));
        // Pelo identificador, na mesma ordem em que a confirmação da composição trava as portarias das linhas.
        foreach (Guid id in lidas.Where(sucessao.Muda).Select(static p => p.Id).Order())
        {
            await LevarAsync(processoId, id, sucessao, cancellationToken).ConfigureAwait(false);
        }
    }

    // Só se trava a portaria que muda: confirmar outra banca pede a linha da portaria dela e não espera a retificação.
    // Toda gravação na portaria espera a trava do processo, que a retificação já tem: a leitura anterior não fica velha.
    private async Task LevarAsync(Guid processoId, Guid portariaId, SucessaoDasAnalises sucessao, CancellationToken cancellationToken)
    {
        PortariaDeDesignacao portaria = (await portarias.ObterParaAlteracaoAsync(processoId, portariaId, cancellationToken)
            .ConfigureAwait(false))!;
        (IReadOnlyList<Guid> analises, IReadOnlyDictionary<Guid, Guid> substitutas) = sucessao.VinculosDepoisDaMudanca(portaria);
        portaria.PassarParaAsAnalises(analises, substitutas);
        portarias.MarcarAlterada(portaria);
    }

    // Processo sem análise publicada não tem vínculo a levar.
    private async Task<IReadOnlyList<AnaliseDoProcesso>> AtuaisAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AnaliseDoProcesso>> lidas = await acesso.LerAsync(processoId, cancellationToken).ConfigureAwait(false);
        return lidas.IsSuccess ? lidas.Value!
            : lidas.Error!.Code == AcessoAoProcesso.NaoEncontrado().Code ? []
            : throw new InvalidOperationException($"A configuração vigente não pôde ser lida: {lidas.Error.Code}.");
    }

    private List<AnaliseDoProcesso> DaVersao(VersaoConfiguracao versao)
    {
        Result<EnvelopeReidratado> lida = codecs.Reidratar(versao);
        return lida.IsSuccess
            ? AcessoAsPortarias.DaConfiguracao(lida.Value!.Configuracao)
            : throw new InvalidOperationException($"A versão que a retificação gerou não se reidrata: {lida.Error!.Code}.");
    }
}
