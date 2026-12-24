namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using DTOs.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O parecer vigente como quem abre o cadastro o vê.</summary>
internal sealed record ParecerVigenteLido(ParecerVigenteDto Parecer)
{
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
/// <param name="MarcacoesDaAtribuicaoAtual">
/// As marcações do último parecer de quem está com o cadastro; vazias quando ele é de outra atribuição ou quem lê não pode vê-las.
/// </param>
internal sealed record AnaliseLida(ParecerVigenteLido? Parecer, UltimaDevolucaoDto? UltimaDevolucao,
    IReadOnlyList<MarcacaoConferida> MarcacoesDaAtribuicaoAtual)
{
    /// <summary>Os itens que quem lê pode ver, com a resposta dos que foram marcados.</summary>
    internal IReadOnlyList<ItemAConferirDto> Responder(IReadOnlyList<ItemAConferirDto> itens) =>
        [.. itens.Select(item => item with
        {
            Resposta = MarcacoesDaAtribuicaoAtual.SingleOrDefault(marcacao => marcacao.Chave == item.Chave)?.Resposta.Codigo(),
        })];
}

/// <summary>
/// Lê o parecer que vale sobre o cadastro ou, quando nenhum vale, a última devolução, com os textos decifrados. Do parecer devolvido só
/// saem as marcações, e só para quem está com o cadastro. Quem pode abrir o cadastro já foi conferido.
/// </summary>
public sealed class LeituraDaAnaliseDoCadastro(IAvaliacoesDaConvocacaoRepository avaliacoes, ICifradorDoParecer cifrador,
    IDesignacoesDeQuemAvaliaRepository designacoes)
{
    internal async Task<AnaliseLida> LerAsync(LeitorDosCadastros leitor, AvaliacaoDaConvocacao avaliacao, CancellationToken cancellationToken) =>
        avaliacao.ParecerVigenteId is { } vigente
            ? await LerComParecerAsync(leitor, avaliacao, vigente, cancellationToken).ConfigureAwait(false)
            : await LerSemParecerAsync(leitor, avaliacao, cancellationToken).ConfigureAwait(false);

    // Quem recebeu o cadastro por redistribuição marca do começo: a resposta de outra atribuição não preenche o item.
    private static bool EhDaAtribuicaoAtual(ParecerDaBanca parecer, AvaliacaoDaConvocacao avaliacao) =>
        parecer.AtribuicaoId is { } atribuicao && atribuicao == avaliacao.AtribuicaoVigenteId;

    private async Task<AnaliseLida> LerSemParecerAsync(
        LeitorDosCadastros leitor, AvaliacaoDaConvocacao avaliacao, CancellationToken cancellationToken)
    {
        DevolucaoDaAvaliacao? devolucao = await avaliacoes.ObterUltimaDevolucaoAsync(avaliacao.Id, cancellationToken).ConfigureAwait(false);
        if (devolucao is null)
        {
            return new(Parecer: null, UltimaDevolucao: null, MarcacoesDaAtribuicaoAtual: []);
        }

        IReadOnlyList<MarcacaoConferida> marcacoes = leitor.EstaCom(avaliacao)
            ? await LerMarcacoesDoDevolvidoAsync(avaliacao, cancellationToken).ConfigureAwait(false)
            : [];
        return new(Parecer: null, await AbrirAsync(leitor, devolucao, cancellationToken).ConfigureAwait(false), marcacoes);
    }

    private async Task<IReadOnlyList<MarcacaoConferida>> LerMarcacoesDoDevolvidoAsync(
        AvaliacaoDaConvocacao avaliacao, CancellationToken cancellationToken)
    {
        ParecerDaBanca? ultimo = await avaliacoes.ObterUltimoParecerAsync(avaliacao.Id, cancellationToken).ConfigureAwait(false);
        return ultimo is not null && EhDaAtribuicaoAtual(ultimo, avaliacao)
            ? (await cifrador.DecifrarMarcacoesAsync(ultimo.Id, ultimo.Marcacoes, cancellationToken).ConfigureAwait(false)).Marcacoes
            : [];
    }

    private async Task<UltimaDevolucaoDto> AbrirAsync(
        LeitorDosCadastros leitor, DevolucaoDaAvaliacao devolucao, CancellationToken cancellationToken)
    {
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

    private async Task<AnaliseLida> LerComParecerAsync(
        LeitorDosCadastros leitor, AvaliacaoDaConvocacao avaliacao, Guid vigente, CancellationToken cancellationToken)
    {
        ParecerDaBanca parecer = await avaliacoes.ObterParecerAsync(vigente, cancellationToken).ConfigureAwait(false);
        ParecerEmClaro claro = await cifrador.DecifrarAsync(parecer, cancellationToken).ConfigureAwait(false);
        AvaliadorDoCadastroDto? autor = await AutorAsync(leitor, parecer, cancellationToken).ConfigureAwait(false);
        return new(new(Projetar(parecer, claro) with { RegistradoPor = autor }), UltimaDevolucao: null,
            EhDaAtribuicaoAtual(parecer, avaliacao) ? claro.Marcacoes.Marcacoes : []);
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

    private static ParecerVigenteDto Projetar(ParecerDaBanca parecer, ParecerEmClaro claro) =>
        parecer.VotacaoId is null ? DoAtoIndividual(parecer, claro) : DaVotacao(parecer, claro.Conteudo);

    private static ParecerVigenteDto DoAtoIndividual(ParecerDaBanca parecer, ParecerEmClaro claro) => new(
        parecer.Id,
        parecer.Numero,
        Resultado(claro.Conteudo),
        claro.Conteudo.MotivoId,
        claro.Conteudo.Texto,
        [.. claro.Documentos.Select(Item)],
        [.. claro.Marcacoes.Marcacoes.Select(static marcacao => new MarcacaoDoParecerDto(marcacao.Chave, marcacao.Resposta.Codigo()))],
        parecer.RegistradoEm);

    // O parecer final de votação é do cadastro inteiro: não decide documento nem tem marcação.
    private static ParecerVigenteDto DaVotacao(ParecerDaBanca parecer, ConteudoDoParecer conteudo) =>
        new(parecer.Id, parecer.Numero, Resultado(conteudo), MotivoFavoravelId: null, TextoDoAceite: null, [], [], parecer.RegistradoEm)
        {
            MotivoId = conteudo.MotivoId,
            Fundamentacao = conteudo.Texto,
            ItensDoEdital = conteudo.ItensDoEdital,
        };

    private static string Resultado(ConteudoDoParecer conteudo) =>
        (conteudo.Deferida ? ResultadoDoParecer.Deferida : ResultadoDoParecer.Indeferida).Codigo();

    private static ItemDoParecerVigenteDto Item(DocumentoDecidido documento) => new(documento.ItemId, documento.Conteudo.Resultado.Codigo(),
        documento.Conteudo.MotivoId, documento.Conteudo.Texto, documento.Conteudo.ItensDoEdital)
    {
        DataDeEmissao = documento.Conteudo.DataDeEmissao,
        DataDeVencimento = documento.Conteudo.DataDeVencimento,
    };
}
