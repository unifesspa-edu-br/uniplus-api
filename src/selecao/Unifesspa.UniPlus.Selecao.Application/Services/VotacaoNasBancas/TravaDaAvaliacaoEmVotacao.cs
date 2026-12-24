namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>A avaliação já bloqueada, com quem pratica o ato e os votos lidos depois dos bloqueios.</summary>
/// <param name="Avaliacao">O cadastro, carregado para alterar.</param>
/// <param name="Designacao">A designação em exercício de quem pratica o ato.</param>
/// <param name="Votacoes">Os votos e as votações encerradas.</param>
/// <param name="Atuacao">A pessoa, os lugares da banca e o instante do ato.</param>
internal sealed record AvaliacaoTravada(AvaliacaoDaConvocacao Avaliacao, DesignacaoNaBanca Designacao,
    VotacoesDaAvaliacao Votacoes, AtuacaoNaVotacao Atuacao);

/// <summary>
/// Bloqueia processo, banca, designação e cadastro, na ordem de <see cref="TravasDoCadastro"/>, e só então lê o instante, a
/// designação, o cadastro, os votos e a composição da banca.
/// </summary>
public sealed class TravaDaAvaliacaoEmVotacao(TravasDoCadastro travas, DesignacaoDeQuemAvaliaSobTrava quemAvalia,
    IAvaliacoesDaConvocacaoRepository avaliacoes, IVotacoesDaAvaliacaoRepository votacoes,
    IComposicaoDaBancaRepository composicoes, AutoriaDoAto autoria)
{
    /// <summary>A designação que mudou e o cadastro não encontrado impedem o resto e saem sozinhos.</summary>
    internal async Task<Result<AvaliacaoTravada>> TomarAsync(PedidoNaVotacao pedido, AvaliacaoEmVotacao lida,
        PermissionRequirement permissao, CancellationToken cancellationToken)
    {
        PessoaDaBanca pessoa = autoria.Autora();
        await travas.TomarAsync(pedido.AtoAutorizado, pedido.ProcessoSeletivoId, pedido.AvaliacaoId, pessoa, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset instante = autoria.Agora();
        DesignacaoNaBanca? designacao = await quemAvalia.ConferirAsync(
            pedido.AtoAutorizado, pedido.ProcessoSeletivoId, pessoa, instante, permissao, cancellationToken).ConfigureAwait(false);
        return designacao is null
            ? Result<AvaliacaoTravada>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou)
            : await LerAsync(pedido, designacao, new(pessoa, lida.Regra, instante), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AvaliacaoTravada>> LerAsync(
        PedidoNaVotacao pedido, DesignacaoNaBanca designacao, QuemPratica quem, CancellationToken cancellationToken)
    {
        CadastroNaBanca? cadastro = await avaliacoes
            .ObterNaBancaAsync(pedido.AvaliacaoId, designacao.BancaId, cancellationToken).ConfigureAwait(false);
        if (cadastro is null) return Result<AvaliacaoTravada>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada());

        VotacoesDaAvaliacao votos = await votacoes.ObterAsync(pedido.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        ComposicaoDaBanca composicao = await composicoes.ObterDaBancaAsync(designacao.BancaId, cancellationToken).ConfigureAwait(false);
        AtuacaoNaVotacao atuacao = new(quem.Pessoa, LugaresDaBanca.Em(composicao, quem.Instante), quem.Regra, quem.Instante);
        return Result<AvaliacaoTravada>.Success(new(cadastro.Avaliacao, designacao, votos, atuacao));
    }

    private sealed record QuemPratica(PessoaDaBanca Pessoa, RegraDeDeliberacao Regra, DateTimeOffset Instante);
}
