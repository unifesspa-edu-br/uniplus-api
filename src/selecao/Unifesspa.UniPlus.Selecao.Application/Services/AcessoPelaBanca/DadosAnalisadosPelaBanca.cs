namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Se o campo pedido é um dos dados que a etapa da banca analisa para aquela pessoa, na versão da configuração fixada no cadastro
/// que a banca recebeu da convocação pedida. Lê respostas da pessoa: só se consulta por quem já pode consultar a avaliação.
/// </summary>
public sealed class DadosAnalisadosPelaBanca(
    IAvaliacoesDaConvocacaoRepository avaliacoes, ConfiguracaoVigenteDoProcesso configuracoes, ApuracaoDosDadosAnalisados apuracao)
{
    /// <returns>Falso quando a banca não recebeu a convocação; o que se analisa em outra convocação da mesma pessoa não conta.</returns>
    internal async Task<bool> IncluemAsync(AlvoDaRevelacaoPelaBanca alvo, CancellationToken cancellationToken)
    {
        IReadOnlyList<CadastroDaInscricao> cadastros = await avaliacoes
            .ListarDaInscricaoAsync(alvo.ProcessoId, alvo.BancaId, alvo.InscricaoId, cancellationToken).ConfigureAwait(false);

        return cadastros.SingleOrDefault(cadastro => cadastro.ConvocacaoId == alvo.ConvocacaoId) is { } recebido
            && (await ApurarAsync(alvo, recebido, cancellationToken).ConfigureAwait(false)).Inclui(alvo.DadoCodigo, alvo.Ocorrencia);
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
