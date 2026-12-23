namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Interfaces;
using Domain.ValueObjects;

/// <summary>
/// O que a inscrição já enviou dos formulários de convocação, visto de uma convocação: a situação de cada formulário em
/// todas elas e as correções que esta recebe, dos formulários que ela mesma enviou.
/// </summary>
internal sealed record EnviosJaFeitos(
    CorrecoesDaInscricao Correcoes, IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> Situacoes)
{
    public static async Task<EnviosJaFeitos> LerAsync(
        FormularioDeUmaConvocacao pedido, IPreenchimentoDaConvocacaoRepository preenchimentos,
        ICorrecaoPendenteRepository correcoes, CancellationToken cancellationToken)
    {
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        CorrecoesDaInscricao daConvocacao = await correcoes
            .ObterDaConvocacaoAsync(pedido.Inscricao.Id, pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        return new(daConvocacao, situacoes);
    }
}
