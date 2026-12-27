namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>
/// Entrega à banca o julgamento em que ela vai atuar. Trava o processo e a banca, lê o instante do ato e só então confere, uma
/// condição de cada vez, porque cada uma depende da anterior: a versão que autorizou o ato ainda vigora, a pessoa ainda está
/// autorizada, o julgamento é desta banca, a banca pode julgar o recurso daquela pessoa e o sistema sabe aplicar a regra dela.
/// Nada é decifrado antes das duas primeiras.
/// </summary>
/// <remarks>
/// A trava do processo é a exclusiva porque a compartilhada deixaria o ato correr junto com a chegada de outro recurso, que muda
/// o prazo e a banca do julgamento, e junto com o cálculo da classificação, que trava o processo em modo compartilhado e não
/// percebe uma decisão gravada enquanto ele lê.
/// </remarks>
public sealed class JulgamentoSobTrava(
    IProcessoSeletivoRepository processos,
    IComposicaoDaBancaRepository composicoes,
    IVerificadorDeAcesso verificador,
    IJulgamentosDeRecurso julgamentos,
    MontagemDaAtuacaoNoJulgamento montagem,
    TimeProvider relogio)
{
    /// <param name="alvo">O julgamento pedido e o ato em que o acesso foi decidido.</param>
    /// <param name="permissao">A permissão do ato, conferida de novo depois das travas.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    internal async Task<Result<AtoNoJulgamento>> ObterAsync(AlvoDoAtoNoJulgamento alvo, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(alvo);
        await processos.TravarSemImpedirLinhasFilhasAsync(alvo.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        await composicoes.TravarParaDecidirAsync(alvo.ProcessoSeletivoId, alvo.BancaId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        VersaoConfiguracao? vigente = await processos.ObterVersaoVigenteAsync(alvo.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente?.Id != alvo.Ato.VersaoConfiguracaoId) { return Result<AtoNoJulgamento>.Failure(AtoAutorizadoDaBanca.ConfiguracaoMudou); }

        return await DesignacaoSobTrava.ConferirAsync(verificador, alvo.Ato, alvo.ProcessoSeletivoId, permissao.Requisito, cancellationToken).ConfigureAwait(false)
            ? await LerAsync(alvo, instante, cancellationToken).ConfigureAwait(false)
            : Result<AtoNoJulgamento>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
    }

    /// <summary>
    /// Para propor, devolver e decidir. A permissão segue a forma de decidir: a da versão vigente na porta e nas travas e, quando a
    /// versão que rege o julgamento decide de outra forma, também a dela, depois de o julgamento ser lido.
    /// </summary>
    internal async Task<Result<AtoNoJulgamento>> ObterParaConduzirAsync(AlvoDoAtoNoJulgamento alvo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(alvo);
        PermissaoSelecao doAto = PermissaoDeConduzirOJulgamento.DoAto(alvo.Ato);
        Result<AtoNoJulgamento> obtido = await ObterAsync(alvo, doAto, cancellationToken).ConfigureAwait(false);
        if (obtido.Value is not { } ato) { return obtido; }

        PermissaoSelecao daRegente = PermissaoDeConduzirOJulgamento.DaAtuacao(ato.Atuacao);
        return daRegente == doAto || await DesignacaoSobTrava
            .ConferirAsync(verificador, alvo.Ato, alvo.ProcessoSeletivoId, daRegente.Requisito, cancellationToken).ConfigureAwait(false)
            ? obtido
            : Result<AtoNoJulgamento>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
    }

    private async Task<Result<AtoNoJulgamento>> LerAsync(AlvoDoAtoNoJulgamento alvo, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        JulgamentoDeRecurso? julgamento = await julgamentos
            .ObterAsync(alvo.ProcessoSeletivoId, alvo.BancaId, alvo.JulgamentoId, cancellationToken).ConfigureAwait(false);
        if (julgamento is null) { return Result<AtoNoJulgamento>.Failure(JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado()); }

        CondicoesDoJulgamento condicoes = await montagem.MontarAsync(julgamento, alvo.BancaId, instante, cancellationToken).ConfigureAwait(false);
        if (condicoes.BancaImpedida) { return Result<AtoNoJulgamento>.Failure(AcessoAoProcesso.NaoEncontrado()); }

        return condicoes.Atuacao is { } atuacao
            ? Result<AtoNoJulgamento>.Success(new(julgamento, atuacao, condicoes.NumeroDaVersaoRegente))
            : Result<AtoNoJulgamento>.Failure(JulgamentoDeRecursoErrors.DeliberacaoNaoSuportada());
    }
}
