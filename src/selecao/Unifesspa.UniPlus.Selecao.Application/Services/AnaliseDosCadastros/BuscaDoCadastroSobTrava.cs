namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="Lido">O cadastro, para alterar, com a chamada e a convocação dele.</param>
/// <param name="Versao">A versão da configuração que a chamada segue.</param>
/// <param name="Banca">A banca dele nessa versão.</param>
internal sealed record CadastroEncontrado(CadastroNaBanca Lido, ConfiguracaoPublicada Versao, BancaDaEtapa Banca)
{
    internal AvaliacaoDaConvocacao Avaliacao => Lido.Avaliacao;
}

/// <summary>Lê, para alterar e com os bloqueios já tomados, o cadastro da banca do pedido.</summary>
public sealed class BuscaDoCadastroSobTrava(IAvaliacoesDaConvocacaoRepository avaliacoes, ConfiguracaoVigenteDoProcesso configuracoes)
{
    /// <returns>
    /// O cadastro, ou nulo quando ele não existe, não é desta banca ou a operação não existe na banca, na versão da configuração que a
    /// chamada segue.
    /// </returns>
    internal async Task<CadastroEncontrado?> EncontrarAsync(AtoAutorizadoDaBanca ato,
        Guid processoSeletivoId, Guid avaliacaoId, BancaDoCadastro daBanca, CancellationToken cancellationToken)
    {
        CadastroNaBanca? cadastro = await avaliacoes
            .ObterNaBancaAsync(avaliacaoId, ato.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        if (cadastro is null)
        {
            return null;
        }

        ConfiguracaoPublicada versao = (await ConfiguracaoDaBancaDoAto.VersaoDaChamadaAsync(
            configuracoes, processoSeletivoId, cadastro.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false)).Configuracao;
        return daBanca(versao, ato.Vinculos.BancaId) is { } banca ? new(cadastro, versao, banca) : null;
    }
}
