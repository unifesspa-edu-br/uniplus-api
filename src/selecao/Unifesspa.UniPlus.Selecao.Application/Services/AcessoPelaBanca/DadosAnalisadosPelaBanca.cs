namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Se o campo pedido é um dos dados que a etapa da banca analisa para aquela pessoa, na versão da configuração fixada no cadastro
/// que a banca recebeu da inscrição. Lê respostas da pessoa: só se consulta por quem já pode consultar a avaliação.
/// </summary>
public sealed class DadosAnalisadosPelaBanca(
    IAvaliacoesDaConvocacaoRepository avaliacoes, ConfiguracaoVigenteDoProcesso configuracoes, ApuracaoDosDadosAnalisados apuracao)
{
    /// <returns>Falso sem cadastro na banca; com mais de uma convocação, basta o campo ser analisado em uma delas.</returns>
    internal async Task<bool> IncluemAsync(AlvoDaRevelacaoPelaBanca alvo, CancellationToken cancellationToken)
    {
        IReadOnlyList<CadastroDaInscricao> cadastros = await avaliacoes
            .ListarDaInscricaoAsync(alvo.ProcessoId, alvo.BancaId, alvo.InscricaoId, cancellationToken).ConfigureAwait(false);
        foreach (CadastroDaInscricao cadastro in cadastros)
        {
            DadosAnalisados analisados = await ApurarAsync(alvo, cadastro, cancellationToken).ConfigureAwait(false);
            if (analisados.Inclui(alvo.DadoCodigo, alvo.Ocorrencia)) return true;
        }

        return false;
    }

    private async Task<DadosAnalisados> ApurarAsync(AlvoDaRevelacaoPelaBanca alvo, CadastroDaInscricao cadastro, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> versao = await configuracoes
            .LerDaVersaoAsync(alvo.ProcessoId, cadastro.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        EtapaProcesso? etapa = versao.IsSuccess
            ? versao.Value!.Configuracao.Avaliacao.Etapas.SingleOrDefault(e => e.Id == alvo.EtapaId && e.Bancas.Any(banca => banca.Id == alvo.BancaId))
            : null;

        return etapa is null
            ? DadosAnalisados.Nenhum
            : await apuracao.ApurarAsync(alvo.ProcessoId, versao.Value!, etapa, (alvo.InscricaoId, cadastro.ModalidadeDeOrigem), cancellationToken)
                .ConfigureAwait(false);
    }
}
