namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>O que se leu para responder a consulta da votação.</summary>
/// <param name="Avaliacao">A avaliação e quem consulta.</param>
/// <param name="Votacoes">Os votos e as votações encerradas.</param>
/// <param name="Composicao">As designações da banca, de onde saem os nomes.</param>
/// <param name="Atuacao">A pessoa, os lugares da banca e o instante da consulta.</param>
/// <param name="RecusasDaSituacao">O que a situação do cadastro recusaria agora.</param>
/// <param name="Avalia">Se a pessoa tem a permissão de avaliar, sem a qual não vota.</param>
internal sealed record VotacaoConsultada(AvaliacaoEmVotacao Avaliacao, VotacoesDaAvaliacao Votacoes, ComposicaoDaBanca Composicao,
    AtuacaoNaVotacao Atuacao, IReadOnlyList<FieldError> RecusasDaSituacao, bool Avalia)
{
    /// <summary>As marcações do voto de quem consulta, com o texto da lista que ela leu ao votar.</summary>
    internal IReadOnlyList<MarcacaoDoParecerDto> MinhasMarcacoes { get; init; } = [];
}

/// <summary>
/// Lê a votação de um cadastro, sem bloqueios e sem gravar. O acesso à inscrição se registra antes da leitura dos votos, sem nome
/// nem conteúdo.
/// </summary>
public sealed class ConsultaDaVotacao(LeituraDaAvaliacaoEmVotacao leitura, IVotacoesDaAvaliacaoRepository votacoes,
    IComposicaoDaBancaRepository composicoes, SituacaoDoCadastroNaVotacao situacao, IVerificadorDeAcesso verificador,
    AutoriaDoAto autoria, ItensDeConferenciaDoCadastro itens)
{
    internal async Task<Result<VotacaoDaAvaliacaoDto>> ConsultarAsync(PedidoNaVotacao pedido, CancellationToken cancellationToken)
    {
        Result<AvaliacaoEmVotacao> lida = await leitura
            .LerAsync(pedido, PermissaoSelecao.AvaliacoesConsultar.Requisito, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) return Result<VotacaoDaAvaliacaoDto>.ValidationFailure(lida.Errors);

        DateTimeOffset instante = autoria.Agora();
        Result<IReadOnlyList<FieldError>> daSituacao = await RecusasDaSituacaoAsync(pedido, lida.Value!, instante, cancellationToken)
            .ConfigureAwait(false);
        return daSituacao.IsFailure
            ? Result<VotacaoDaAvaliacaoDto>.ValidationFailure(daSituacao.Errors)
            : await ResponderAsync(await LerVotosAsync(pedido, lida.Value!, daSituacao.Value!, instante, cancellationToken)
                .ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<VotacaoDaAvaliacaoDto>> ResponderAsync(VotacaoConsultada consultada, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<MarcacaoDoParecerDto>> minhas = await MinhasMarcacoesAsync(consultada, cancellationToken)
            .ConfigureAwait(false);
        return minhas.IsFailure
            ? Result<VotacaoDaAvaliacaoDto>.Failure(minhas.Error!)
            : Result<VotacaoDaAvaliacaoDto>.Success(ProjecaoDaVotacao.Projetar(consultada with { MinhasMarcacoes = minhas.Value! }));
    }

    private async Task<Result<IReadOnlyList<MarcacaoDoParecerDto>>> MinhasMarcacoesAsync(
        VotacaoConsultada consultada, CancellationToken cancellationToken)
    {
        ConteudoDasMarcacoes? dadas = consultada.Votacoes
            .ParticipacaoDe(consultada.Atuacao, consultada.RecusasDaSituacao).MeuVoto?.LerEmClaro().Marcacoes;
        if (dadas is not { Marcacoes.Count: > 0 })
        {
            return Result<IReadOnlyList<MarcacaoDoParecerDto>>.Success([]);
        }

        AvaliacaoEmVotacao avaliacao = consultada.Avaliacao;
        Result<IReadOnlyList<ItemAConferirDto>> lidos = await itens.DaListaLidaAsync(dadas.EscolhaDaListaId,
            avaliacao.Avaliacao.Id, avaliacao.Cadastro.NaVersao, avaliacao.Leitor, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<IReadOnlyList<MarcacaoDoParecerDto>>.Failure(lidos.Error!)
            : Result<IReadOnlyList<MarcacaoDoParecerDto>>.Success(ItensDeConferenciaDoCadastro.ComTexto(dadas.Marcacoes, lidos.Value!));
    }

    private async Task<Result<IReadOnlyList<FieldError>>> RecusasDaSituacaoAsync(
        PedidoNaVotacao pedido, AvaliacaoEmVotacao lida, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        bool enviou = await situacao.EnviouNestaConvocacaoAsync(lida.Encaminhamento, cancellationToken).ConfigureAwait(false);
        return await situacao.RecusasAsync(pedido.AtoAutorizado, lida.Encaminhamento, enviou, instante, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<VotacaoConsultada> LerVotosAsync(PedidoNaVotacao pedido, AvaliacaoEmVotacao lida,
        IReadOnlyList<FieldError> daSituacao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        VotacoesDaAvaliacao votos = await votacoes.ObterAsync(pedido.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        ComposicaoDaBanca composicao = await composicoes
            .ObterDaBancaAsync(lida.Leitor.BancaId, cancellationToken).ConfigureAwait(false);
        AtuacaoNaVotacao atuacao = new(autoria.Autora(), LugaresDaBanca.Em(composicao, instante), lida.Regra, instante);
        return new(lida, votos, composicao, atuacao, daSituacao,
            await AvaliaAsync(pedido, cancellationToken).ConfigureAwait(false));
    }

    // Só pergunta: a consulta já decidiu e registrou o acesso.
    private async Task<bool> AvaliaAsync(PedidoNaVotacao pedido, CancellationToken cancellationToken)
    {
        PermissionRequirement avaliar = PermissaoSelecao.AvaliacoesAvaliar.Requisito;
        Result<ResourceContext> recurso = pedido.AtoAutorizado.Recurso(pedido.ProcessoSeletivoId, avaliar.Sensibilidade);
        return recurso.IsSuccess && await verificador.PodeAsync(avaliar, recurso.Value!, cancellationToken)
            .ConfigureAwait(false) == ResultadoDoAcesso.Permitido;
    }
}
