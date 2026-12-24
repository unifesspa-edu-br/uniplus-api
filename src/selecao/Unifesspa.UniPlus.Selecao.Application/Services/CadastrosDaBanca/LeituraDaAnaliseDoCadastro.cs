namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using DTOs.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O parecer vigente como quem abre o cadastro o vê, e se ele foi registrado na atribuição atual.</summary>
internal sealed record ParecerVigenteLido(ParecerVigenteDto Parecer, bool DaAtribuicaoAtual)
{
    // Quem recebeu o cadastro por redistribuição marca do começo: a resposta de outra atribuição não preenche o item.
    internal IReadOnlyList<ItemAConferirDto> Responder(IReadOnlyList<ItemAConferirDto> itens) => DaAtribuicaoAtual
        ? [.. itens.Select(item => item with { Resposta = Parecer.Marcacoes.SingleOrDefault(marcacao => marcacao.Chave == item.Chave)?.Resposta })]
        : itens;

    /// <summary>
    /// O parecer sem o que quem lê não pode ver. Do documento que a pessoa não pode abrir, ou que a leitura já não traz, sai só o
    /// resultado; havendo algum, a justificativa do aceite, que fala dos documentos em conjunto, também não sai. A marcação de um
    /// item de conferência que depende de dado sem permissão não sai.
    /// </summary>
    internal ParecerVigenteDto ParaQuemLe(ConteudoDoCadastro conteudo)
    {
        HashSet<Guid> abriveis = [.. conteudo.Documentos.ItensAbriveis()];
        return Parecer with
        {
            TextoDoAceite = Parecer.Itens.All(item => abriveis.Contains(item.ItemId)) ? Parecer.TextoDoAceite : null,
            Itens = [.. Parecer.Itens.Select(item => abriveis.Contains(item.ItemId) ? item : item.SoComOResultado())],
            Marcacoes = [.. Parecer.Marcacoes.Where(marcacao => conteudo.ItensDeConferencia.Any(item => item.Chave == marcacao.Chave))],
        };
    }

    public override string ToString() => nameof(ParecerVigenteLido);
}

/// <summary>O que a banca já fez no cadastro: o parecer que vale ou, sem ele, a última devolução; os dois nulos quando não há nenhum.</summary>
internal sealed record AnaliseLida(ParecerVigenteLido? Parecer, UltimaDevolucaoDto? UltimaDevolucao);

/// <summary>
/// Lê o parecer que vale sobre o cadastro ou, quando nenhum vale, a última devolução, com os textos decifrados. Quem pode abrir o
/// cadastro já foi conferido.
/// </summary>
public sealed class LeituraDaAnaliseDoCadastro(IAvaliacoesDaConvocacaoRepository avaliacoes, ICifradorDoParecer cifrador,
    IDesignacoesDeQuemAvaliaRepository designacoes)
{
    internal async Task<AnaliseLida> LerAsync(LeitorDosCadastros leitor, AvaliacaoDaConvocacao avaliacao, CancellationToken cancellationToken) =>
        avaliacao.ParecerVigenteId is { } vigente
            ? new(await LerParecerAsync(leitor, avaliacao, vigente, cancellationToken).ConfigureAwait(false), UltimaDevolucao: null)
            : new(Parecer: null, await LerDevolucaoAsync(leitor, avaliacao.Id, cancellationToken).ConfigureAwait(false));

    private async Task<UltimaDevolucaoDto?> LerDevolucaoAsync(LeitorDosCadastros leitor, Guid avaliacaoId, CancellationToken cancellationToken)
    {
        DevolucaoDaAvaliacao? devolucao = await avaliacoes.ObterUltimaDevolucaoAsync(avaliacaoId, cancellationToken).ConfigureAwait(false);
        if (devolucao is null)
        {
            return null;
        }

        ConteudoDaDevolucao claro = await cifrador
            .DecifrarDevolucaoAsync(devolucao.Id, devolucao.Justificativa, cancellationToken).ConfigureAwait(false);
        return new(devolucao.DevolvidaEm, claro.Justificativa.ParaTexto())
        {
            DevolvidaPor = await QuemDevolveuAsync(leitor, devolucao, cancellationToken).ConfigureAwait(false),
        };
    }

    // A devolução guarda a conta de quem devolveu; a designação é a que a pessoa exercia na banca naquele instante.
    private async Task<AvaliadorDoCadastroDto?> QuemDevolveuAsync(
        LeitorDosCadastros leitor, DevolucaoDaAvaliacao devolucao, CancellationToken cancellationToken)
    {
        if (!leitor.Conduz)
        {
            return null;
        }

        DesignacaoNaBanca? designacao = await designacoes.ObterEmExercicioAsync(leitor.BancaId,
            new(devolucao.DevolvidaPorEmissor, devolucao.DevolvidaPorContaId), devolucao.DevolvidaEm, cancellationToken).ConfigureAwait(false);
        return designacao is null ? null : new(designacao.Id, designacao.Pessoa.Nome);
    }

    private async Task<ParecerVigenteLido> LerParecerAsync(
        LeitorDosCadastros leitor, AvaliacaoDaConvocacao avaliacao, Guid vigente, CancellationToken cancellationToken)
    {
        ParecerDaBanca parecer = await ObterAsync(avaliacao.Id, vigente, cancellationToken).ConfigureAwait(false);
        ParecerEmClaro claro = await cifrador.DecifrarAsync(parecer, cancellationToken).ConfigureAwait(false);
        AvaliadorDoCadastroDto? autor = await AutorAsync(leitor, parecer, cancellationToken).ConfigureAwait(false);
        return new(Projetar(parecer, claro) with { RegistradoPor = autor }, parecer.AtribuicaoId == avaliacao.AtribuicaoVigenteId);
    }

    // O vigente é sempre o último: a devolução o retira, e o seguinte nasce depois dele.
    private async Task<ParecerDaBanca> ObterAsync(Guid avaliacaoId, Guid vigente, CancellationToken cancellationToken)
    {
        ParecerDaBanca? ultimo = await avaliacoes.ObterUltimoParecerAsync(avaliacaoId, cancellationToken).ConfigureAwait(false);
        return ultimo?.Id == vigente ? ultimo : throw new InvalidOperationException("O parecer vigente do cadastro não é o último registrado.");
    }

    private async Task<AvaliadorDoCadastroDto?> AutorAsync(LeitorDosCadastros leitor, ParecerDaBanca parecer, CancellationToken cancellationToken)
    {
        if (!leitor.Conduz)
        {
            return null;
        }

        IReadOnlyDictionary<Guid, string?> nomes =
            await designacoes.ObterNomesAsync([parecer.DesignacaoId], leitor.BancaId, cancellationToken).ConfigureAwait(false);
        return new(parecer.DesignacaoId, nomes.GetValueOrDefault(parecer.DesignacaoId));
    }

    private static ParecerVigenteDto Projetar(ParecerDaBanca parecer, ParecerEmClaro claro) => new(
        parecer.Id,
        parecer.Numero,
        (claro.Conteudo.Deferida ? ResultadoDoParecer.Deferida : ResultadoDoParecer.Indeferida).Codigo(),
        claro.Conteudo.MotivoId,
        claro.Conteudo.Texto,
        [.. claro.Documentos.Select(Item)],
        [.. claro.Marcacoes.Marcacoes.Select(static marcacao => new MarcacaoDoParecerDto(marcacao.Chave, marcacao.Resposta.Codigo()))],
        parecer.RegistradoEm);

    private static ItemDoParecerVigenteDto Item(DocumentoDecidido documento) => new(documento.ItemId, documento.Conteudo.Resultado.Codigo(),
        documento.Conteudo.MotivoId, documento.Conteudo.Texto, documento.Conteudo.ItensDoEdital)
    {
        DataDeEmissao = documento.Conteudo.DataDeEmissao,
        DataDeVencimento = documento.Conteudo.DataDeVencimento,
    };
}
