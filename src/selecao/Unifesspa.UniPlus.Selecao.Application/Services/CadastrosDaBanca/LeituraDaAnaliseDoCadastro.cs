namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using DTOs.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O que se vê de um parecer por quem não abre todos os documentos dele. Do documento que a pessoa não pode abrir, ou que a leitura
/// já não traz, sai só o resultado; e o texto que fala dos documentos em conjunto só sai para quem abre todos.
/// </summary>
internal sealed class DocumentosQueQuemLeAbre(IEnumerable<Guid> itensAbriveis)
{
    private readonly HashSet<Guid> _abriveis = [.. itensAbriveis];

    internal bool Abre(Guid itemId) => _abriveis.Contains(itemId);

    internal string? TextoSobreOConjunto(string? texto, IEnumerable<Guid> itens) => itens.All(Abre) ? texto : null;
}

/// <summary>O parecer vigente como quem abre o cadastro o vê.</summary>
internal sealed record ParecerVigenteLido(ParecerVigenteDto Parecer)
{
    /// <summary>
    /// O parecer sem o que quem lê não pode ver, pela regra de <see cref="DocumentosQueQuemLeAbre"/>, em que a justificativa do
    /// aceite é o texto sobre o conjunto. As marcações já vêm só dos itens que quem lê pode ver.
    /// </summary>
    internal ParecerVigenteDto ParaQuemLe(ConteudoDoCadastro conteudo)
    {
        DocumentosQueQuemLeAbre leitura = new(conteudo.Documentos.ItensAbriveis());
        return Parecer with
        {
            TextoDoAceite = leitura.TextoSobreOConjunto(Parecer.TextoDoAceite, Parecer.Itens.Select(static item => item.ItemId)),
            Itens = [.. Parecer.Itens.Select(item => leitura.Abre(item.ItemId) ? item : item.SoComOResultado())],
        };
    }

    public override string ToString() => nameof(ParecerVigenteLido);
}

/// <summary>O que a banca já fez no cadastro: o parecer que vale ou, sem ele, a última devolução; os dois nulos quando não há nenhum.</summary>
/// <param name="MarcacoesDaAtribuicaoAtual">
/// As marcações do último parecer de quem está com o cadastro ou da pré-análise concluída; vazias quando o parecer é de outra atribuição
/// ou quem lê não pode vê-las.
/// </param>
internal sealed record AnaliseLida(ParecerVigenteLido? Parecer, UltimaDevolucaoDto? UltimaDevolucao,
    IReadOnlyList<MarcacaoDoParecerDto> MarcacoesDaAtribuicaoAtual)
{
    /// <summary>
    /// Os itens que quem lê pode ver, com a resposta dos que foram marcados. A resposta só se conserva no item de mesma chave e mesmo
    /// texto: depois de uma troca de lista, o item que mudou volta sem resposta.
    /// </summary>
    internal IReadOnlyList<ItemAConferirDto> Responder(IReadOnlyList<ItemAConferirDto> itens) =>
        [.. itens.Select(item => item with
        {
            Resposta = MarcacoesDaAtribuicaoAtual
                .SingleOrDefault(marcacao => marcacao.Chave == item.Chave && marcacao.Texto == item.Texto)?.Resposta,
        })];
}

/// <summary>O cadastro que se abre, de que se lê a análise já feita.</summary>
/// <param name="Leitor">Quem abre.</param>
/// <param name="Avaliacao">A avaliação do cadastro.</param>
/// <param name="NaVersao">O cadastro na versão que a chamada segue.</param>
/// <param name="Conteudo">O que se lê dele agora.</param>
internal sealed record CadastroAbertoParaLer(
    LeitorDosCadastros Leitor, AvaliacaoDaConvocacao Avaliacao, CadastroNaVersao NaVersao, ConteudoDoCadastro Conteudo);

/// <summary>
/// Lê o parecer que vale sobre o cadastro ou, quando nenhum vale, a última devolução, com os textos decifrados. Do parecer devolvido só
/// saem as marcações, e só para quem está com o cadastro; da pré-análise concluída, as marcações dela; da pré-análise devolvida, a
/// justificativa, só para quem está com ela. Quem pode abrir o cadastro já foi conferido.
/// </summary>
public sealed class LeituraDaAnaliseDoCadastro(IAvaliacoesDaConvocacaoRepository avaliacoes, ICifradorDoParecer cifrador,
    IDesignacoesDeQuemAvaliaRepository designacoes, ItensDeConferenciaDoCadastro itens)
{
    internal async Task<Result<AnaliseLida>> LerAsync(CadastroAbertoParaLer aberto, CancellationToken cancellationToken) =>
        aberto.Avaliacao switch
        {
            { ParecerVigenteId: { } vigente } => await LerComParecerAsync(aberto, vigente, cancellationToken).ConfigureAwait(false),
            { SituacaoDaPreAnalise: SituacaoDaPreAnalise.Concluida } =>
                await LerPreAnaliseConcluidaAsync(aberto, cancellationToken).ConfigureAwait(false),
            _ => await LerSemParecerAsync(aberto, cancellationToken).ConfigureAwait(false),
        };

    // Quem recebeu o cadastro por redistribuição marca do começo: a resposta de outra atribuição não preenche o item.
    private static bool EhDaAtribuicaoAtual(ParecerDaBanca parecer, AvaliacaoDaConvocacao avaliacao) =>
        parecer.AtribuicaoId is { } atribuicao && atribuicao == avaliacao.AtribuicaoVigenteId;

    // A conclusão apaga o rascunho: as respostas passam a ser as que ela registrou, também para quem só conduz a banca.
    private async Task<Result<AnaliseLida>> LerPreAnaliseConcluidaAsync(CadastroAbertoParaLer aberto, CancellationToken cancellationToken)
    {
        ConclusaoDaPreAnalise conclusao = await avaliacoes.ObterUltimaConclusaoAsync(aberto.Avaliacao.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"A pré-análise {aberto.Avaliacao.Id} está concluída e não tem conclusão registrada.");
        ConteudoDasMarcacoes dadas = await cifrador
            .DecifrarMarcacoesAsync(conclusao.Id, conclusao.Marcacoes, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<MarcacaoDoParecerDto>> marcacoes = await ComTextoAsync(aberto, dadas, cancellationToken).ConfigureAwait(false);
        return marcacoes.IsFailure
            ? Result<AnaliseLida>.Failure(marcacoes.Error!)
            : Result<AnaliseLida>.Success(new(Parecer: null, UltimaDevolucao: null, marcacoes.Value!));
    }

    private async Task<Result<AnaliseLida>> LerSemParecerAsync(CadastroAbertoParaLer aberto, CancellationToken cancellationToken)
    {
        DevolucaoDaAvaliacao? devolucao = await avaliacoes
            .ObterUltimaDevolucaoAsync(aberto.Avaliacao.Id, cancellationToken).ConfigureAwait(false);
        if (devolucao is null)
        {
            return Result<AnaliseLida>.Success(new(Parecer: null,
                await DaPreAnaliseDevolvidaAsync(aberto, cancellationToken).ConfigureAwait(false), MarcacoesDaAtribuicaoAtual: []));
        }

        Result<IReadOnlyList<MarcacaoDoParecerDto>> marcacoes = await LerMarcacoesDoDevolvidoAsync(aberto, cancellationToken)
            .ConfigureAwait(false);
        return marcacoes.IsFailure
            ? Result<AnaliseLida>.Failure(marcacoes.Error!)
            : Result<AnaliseLida>.Success(new(Parecer: null,
                await AbrirAsync(aberto.Leitor, devolucao, cancellationToken).ConfigureAwait(false), marcacoes.Value!));
    }

    // Só quem vai refazer a pré-análise lê o motivo da devolução, e só até concluir de novo.
    private async Task<UltimaDevolucaoDto?> DaPreAnaliseDevolvidaAsync(CadastroAbertoParaLer aberto, CancellationToken cancellationToken)
    {
        if (aberto.Conteudo.PreAnalise is null || !aberto.Leitor.EstaCom(aberto.Avaliacao)
            || await avaliacoes.ObterReaberturaDaUltimaConclusaoAsync(aberto.Avaliacao.Id, cancellationToken).ConfigureAwait(false)
                is not { Justificativa: { } cifrada } devolucao)
        {
            return null;
        }

        ConteudoDaDevolucao claro = await cifrador
            .DecifrarDevolucaoAsync(devolucao.Id, cifrada, cancellationToken).ConfigureAwait(false);
        return new(devolucao.ReabertaEm, claro.Justificativa.ParaTexto());
    }

    private async Task<Result<IReadOnlyList<MarcacaoDoParecerDto>>> LerMarcacoesDoDevolvidoAsync(
        CadastroAbertoParaLer aberto, CancellationToken cancellationToken)
    {
        ParecerDaBanca? ultimo = aberto.Leitor.EstaCom(aberto.Avaliacao)
            ? await avaliacoes.ObterUltimoParecerAsync(aberto.Avaliacao.Id, cancellationToken).ConfigureAwait(false)
            : null;
        if (ultimo is null || !EhDaAtribuicaoAtual(ultimo, aberto.Avaliacao))
        {
            return Result<IReadOnlyList<MarcacaoDoParecerDto>>.Success([]);
        }

        ConteudoDasMarcacoes dadas = await cifrador
            .DecifrarMarcacoesAsync(ultimo.Id, ultimo.Marcacoes, cancellationToken).ConfigureAwait(false);
        return await ComTextoAsync(aberto, dadas, cancellationToken).ConfigureAwait(false);
    }

    // A lista lida ao marcar pode não ser mais a que vale: o texto sai da que o parecer registrou.
    private async Task<Result<IReadOnlyList<MarcacaoDoParecerDto>>> ComTextoAsync(
        CadastroAbertoParaLer aberto, ConteudoDasMarcacoes dadas, CancellationToken cancellationToken)
    {
        if (dadas.Marcacoes.Count == 0 || dadas.EscolhaDaListaId == aberto.Conteudo.EscolhaDaListaId)
        {
            return Result<IReadOnlyList<MarcacaoDoParecerDto>>.Success(
                ItensDeConferenciaDoCadastro.ComTexto(dadas.Marcacoes, aberto.Conteudo.ItensDeConferencia));
        }

        Result<IReadOnlyList<ItemAConferirDto>> lidos = await itens.DaListaLidaAsync(
            dadas.EscolhaDaListaId, aberto.Avaliacao.Id, aberto.NaVersao, aberto.Leitor, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<IReadOnlyList<MarcacaoDoParecerDto>>.Failure(lidos.Error!)
            : Result<IReadOnlyList<MarcacaoDoParecerDto>>.Success(ItensDeConferenciaDoCadastro.ComTexto(dadas.Marcacoes, lidos.Value!));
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

    private async Task<Result<AnaliseLida>> LerComParecerAsync(
        CadastroAbertoParaLer aberto, Guid vigente, CancellationToken cancellationToken)
    {
        ParecerDaBanca parecer = await avaliacoes.ObterParecerAsync(vigente, cancellationToken).ConfigureAwait(false);
        ParecerEmClaro claro = await cifrador.DecifrarAsync(parecer, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<MarcacaoDoParecerDto>> marcacoes = await ComTextoAsync(aberto, claro.Marcacoes, cancellationToken)
            .ConfigureAwait(false);
        if (marcacoes.IsFailure)
        {
            return Result<AnaliseLida>.Failure(marcacoes.Error!);
        }

        AvaliadorDoCadastroDto? autor = await AutorAsync(aberto.Leitor, parecer, cancellationToken).ConfigureAwait(false);
        return Result<AnaliseLida>.Success(new(new(Projetar(parecer, claro, marcacoes.Value!) with { RegistradoPor = autor }),
            UltimaDevolucao: null, EhDaAtribuicaoAtual(parecer, aberto.Avaliacao) ? marcacoes.Value! : []));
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

    private static ParecerVigenteDto Projetar(
        ParecerDaBanca parecer, ParecerEmClaro claro, IReadOnlyList<MarcacaoDoParecerDto> marcacoes) =>
        parecer.VotacaoId is null ? DoAtoIndividual(parecer, claro, marcacoes) : DaVotacao(parecer, claro.Conteudo);

    private static ParecerVigenteDto DoAtoIndividual(
        ParecerDaBanca parecer, ParecerEmClaro claro, IReadOnlyList<MarcacaoDoParecerDto> marcacoes) => new(
        parecer.Id,
        parecer.Numero,
        Resultado(claro.Conteudo),
        claro.Conteudo.MotivoId,
        claro.Conteudo.Texto,
        [.. claro.Documentos.Select(Item)],
        marcacoes,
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
