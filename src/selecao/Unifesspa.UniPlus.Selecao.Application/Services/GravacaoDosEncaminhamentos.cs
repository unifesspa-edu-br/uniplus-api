namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Inclui, para cada banca de cada convocação da chamada, o encaminhamento e a avaliação dele. Não calcula a banca, não trava o
/// processo e não confirma a transação: quem publica a chamada já fez o cálculo e a trava, e confirma tudo junto.
/// </summary>
public sealed class GravacaoDosEncaminhamentos(IEncaminhamentosDaConvocacaoRepository encaminhamentos, TimeProvider relogio)
{
    public async Task IncluirAsync(ChamadaDosConvocados chamada, IReadOnlyCollection<ConvocacaoComBancas> convocacoes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chamada);
        ArgumentNullException.ThrowIfNull(convocacoes);
        DateTimeOffset instante = relogio.GetUtcNow();
        EncaminhamentoDaConvocacao[] conjunto = [.. convocacoes.SelectMany(convocacao => convocacao.Bancas
            .Select(banca => EncaminhamentoDaConvocacao.Criar(chamada, convocacao.Convocacao, banca, instante)))];
        foreach (EncaminhamentoDaConvocacao encaminhamento in conjunto)
            await encaminhamentos.AdicionarAsync(encaminhamento, AvaliacaoDaConvocacao.Do(encaminhamento), cancellationToken).ConfigureAwait(false);
    }
}
