namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os bloqueios de quem assume, atribui, avalia ou devolve cadastros, sempre na mesma ordem, para que dois pedidos nunca esperem um pelo
/// outro. O instante do ato e toda leitura que decide vêm depois do último.
/// </summary>
/// <remarks>
/// O processo e a banca, compartilhados, seguram a retificação e a revogação da designação. A designação de quem assume faz os pedidos da
/// mesma pessoa contarem os cadastros um depois do outro, assim como a de quem recebe uma atribuição, e a avaliação decide a disputa pelo
/// mesmo cadastro.
/// </remarks>
public sealed class TravasDoCadastro(IProcessoSeletivoRepository processos, IComposicaoDaBancaRepository composicoes,
    IDesignacoesDeQuemAvaliaRepository designacoes, IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    /// <summary>Os bloqueios sobre um cadastro para assumi-lo, registrar o parecer ou devolvê-lo; a designação bloqueada é a de quem faz o pedido.</summary>
    public async Task TomarAsync(AtoAutorizadoDaBanca ato, Guid processoSeletivoId, Guid avaliacaoId, PessoaDaBanca pessoa,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ato);
        Guid bancaId = ato.Vinculos.BancaId;
        await TomarDaPessoaAsync(processoSeletivoId, bancaId, pessoa, cancellationToken).ConfigureAwait(false);
        await avaliacoes.TravarAsync(avaliacaoId, bancaId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Os bloqueios para devolver uma pré-análise: o processo, as duas bancas na ordem dos identificadores, a designação de quem devolve,
    /// na banca de análise, e a pré-análise.
    /// </summary>
    public async Task TomarDaPreAnaliseAsync(AtoAutorizadoDaBanca ato,
        (Guid ProcessoSeletivoId, Guid BancaId, Guid AvaliacaoId) preAnalise, PessoaDaBanca pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ato);
        await processos.TravarParaLeituraAsync(preAnalise.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        foreach (Guid bancaId in new[] { ato.Vinculos.BancaId, preAnalise.BancaId }.Order())
        {
            await composicoes.TravarParaDecidirAsync(preAnalise.ProcessoSeletivoId, bancaId, cancellationToken).ConfigureAwait(false);
        }

        await designacoes.TravarDaPessoaAsync(ato.Vinculos.BancaId, pessoa, cancellationToken).ConfigureAwait(false);
        await avaliacoes.TravarAsync(preAnalise.AvaliacaoId, preAnalise.BancaId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Os bloqueios de quem faz o pedido na banca, antes de se saber sobre qual cadastro ele decide.</summary>
    public async Task TomarDaPessoaAsync(Guid processoSeletivoId, Guid bancaId, PessoaDaBanca pessoa, CancellationToken cancellationToken)
    {
        await TravarProcessoEBancaAsync(processoSeletivoId, bancaId, cancellationToken).ConfigureAwait(false);
        await designacoes.TravarDaPessoaAsync(bancaId, pessoa, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>O destino ausente e a lista vazia, que o pedido já recusa, não têm o que bloquear.</summary>
    public async Task TomarAsync(AtribuirCadastrosCommand pedido, IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(avaliacaoIds);
        Guid bancaId = pedido.AtoAutorizado.Vinculos.BancaId;
        await TravarProcessoEBancaAsync(pedido.ProcessoSeletivoId, bancaId, cancellationToken).ConfigureAwait(false);
        if (pedido.DesignacaoId is { } destino) await designacoes.TravarAsync(destino, bancaId, cancellationToken).ConfigureAwait(false);
        if (avaliacaoIds.Count > 0) await avaliacoes.TravarAsync(avaliacaoIds, bancaId, cancellationToken).ConfigureAwait(false);
    }

    private async Task TravarProcessoEBancaAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken)
    {
        await processos.TravarParaLeituraAsync(processoId, cancellationToken).ConfigureAwait(false);
        await composicoes.TravarParaDecidirAsync(processoId, bancaId, cancellationToken).ConfigureAwait(false);
    }
}
