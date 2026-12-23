namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O cadastro e a banca dele, como ela está na versão da configuração que a chamada segue.</summary>
internal sealed record CadastroEncontrado(CadastroNaBanca Lido, BancaDaEtapa Banca)
{
    internal AvaliacaoDaConvocacao Avaliacao => Lido.Avaliacao;

    internal Guid ChamadaId => Lido.ChamadaId;
}

/// <summary>Lê, para alterar e com os bloqueios já tomados, o cadastro da banca do pedido.</summary>
public sealed class BuscaDoCadastroSobTrava(IAvaliacoesDaConvocacaoRepository avaliacoes, ConfiguracaoVigenteDoProcesso configuracoes)
{
    /// <returns>
    /// O cadastro, ou nulo quando ele não existe, não é desta banca ou a banca não distribui cadastros na versão da configuração
    /// que a chamada segue.
    /// </returns>
    internal Task<CadastroEncontrado?> EncontrarAsync(AtoAutorizadoDaBanca ato,
        Guid processoSeletivoId, Guid avaliacaoId, CancellationToken cancellationToken) =>
        LerAsync(ato, avaliacaoId, versao => ConfiguracaoDaBancaDoAto.BancaDaChamadaAsync(
            configuracoes, ato, processoSeletivoId, versao, cancellationToken), cancellationToken);

    /// <returns>
    /// O cadastro, ou nulo quando ele não existe, não é desta banca ou ninguém assume cadastros nela na versão da configuração que a
    /// chamada segue. A banca que confere e pede reenvio também entra.
    /// </returns>
    internal Task<CadastroEncontrado?> EncontrarParaAssumirAsync(AtoAutorizadoDaBanca ato,
        Guid processoSeletivoId, Guid avaliacaoId, CancellationToken cancellationToken) =>
        LerAsync(ato, avaliacaoId, versao => ConfiguracaoDaBancaDoAto.BancaDaChamadaParaAssumirAsync(
            configuracoes, ato, processoSeletivoId, versao, cancellationToken), cancellationToken);

    private async Task<CadastroEncontrado?> LerAsync(AtoAutorizadoDaBanca ato, Guid avaliacaoId,
        Func<Guid, Task<BancaDaEtapa?>> bancaNaVersao, CancellationToken cancellationToken)
    {
        CadastroNaBanca? cadastro = await avaliacoes
            .ObterNaBancaAsync(avaliacaoId, ato.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        return cadastro is not null && await bancaNaVersao(cadastro.VersaoConfiguracaoId).ConfigureAwait(false) is { } banca
            ? new(cadastro, banca) : null;
    }
}
