namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O cadastro e a banca dele, como ela está na versão da configuração que a chamada segue.</summary>
internal sealed record CadastroEncontrado(AvaliacaoDaConvocacao Avaliacao, Guid ChamadaId, BancaDaEtapa Banca);

/// <summary>Lê, para alterar e com os bloqueios já tomados, o cadastro da banca do pedido.</summary>
public sealed class BuscaDoCadastroSobTrava(IAvaliacoesDaConvocacaoRepository avaliacoes, ConfiguracaoVigenteDoProcesso configuracoes)
{
    /// <returns>
    /// O cadastro, ou nulo quando ele não existe, não é desta banca ou a banca não distribui cadastros na versão da configuração
    /// que a chamada segue.
    /// </returns>
    internal async Task<CadastroEncontrado?> EncontrarAsync(AtoAutorizadoDaBanca ato,
        Guid processoSeletivoId, Guid avaliacaoId, CancellationToken cancellationToken)
    {
        CadastroNaBanca? cadastro = await avaliacoes
            .ObterNaBancaAsync(avaliacaoId, ato.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        if (cadastro is null)
        {
            return null;
        }

        BancaDaEtapa? banca = await ConfiguracaoDaBancaDoAto.BancaDaChamadaAsync(
            configuracoes, ato, processoSeletivoId, cadastro.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        return banca is null ? null : new(cadastro.Avaliacao, cadastro.ChamadaId, banca);
    }
}
