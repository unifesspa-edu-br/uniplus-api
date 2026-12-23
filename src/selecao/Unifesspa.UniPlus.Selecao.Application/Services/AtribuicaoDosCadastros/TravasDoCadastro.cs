namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os bloqueios de quem assume um cadastro, sempre na mesma ordem, para que dois pedidos nunca esperem um pelo outro. O instante do ato e
/// toda leitura que decide vêm depois do último.
/// </summary>
/// <remarks>
/// O processo e a banca, compartilhados, seguram a retificação e a revogação da designação. A designação de quem assume faz os pedidos da
/// mesma pessoa contarem os cadastros um depois do outro, e a avaliação decide a disputa pelo mesmo cadastro.
/// </remarks>
public sealed class TravasDoCadastro(IProcessoSeletivoRepository processos, IComposicaoDaBancaRepository composicoes,
    IDesignacoesDeQuemAvaliaRepository designacoes, IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    public async Task TomarAsync(AssumirCadastroCommand pedido, PessoaDaBanca pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Guid bancaId = pedido.AtoAutorizado.Vinculos.BancaId;
        await processos.TravarParaLeituraAsync(pedido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        await composicoes.TravarParaDecidirAsync(pedido.ProcessoSeletivoId, bancaId, cancellationToken).ConfigureAwait(false);
        await designacoes.TravarDaPessoaAsync(bancaId, pessoa, cancellationToken).ConfigureAwait(false);
        await avaliacoes.TravarAsync(pedido.AvaliacaoId, bancaId, cancellationToken).ConfigureAwait(false);
    }
}
