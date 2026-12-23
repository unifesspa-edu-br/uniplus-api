namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Enums;

using Kernel.Results;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <summary>Uma marcação salva antes do registro final, com o que a sustenta (UNI-REQ-0652).</summary>
/// <param name="Chave">O item da lista de conferência.</param>
/// <param name="Resposta">A resposta marcada.</param>
/// <param name="MarcadaEm">Quando a resposta passou a ser esta.</param>
/// <param name="Comprovantes">Os envios que a pessoa que marcou tinha diante de si, os mesmos da versão do cadastro lida.</param>
public sealed record MarcacaoDoRascunho(
    string Chave, RespostaDaConferencia Resposta, DateTimeOffset MarcadaEm, IReadOnlyList<Guid> Comprovantes)
{
    public override string ToString() => nameof(MarcacaoDoRascunho);
}

/// <summary>O rascunho depois de um pedido de gravação.</summary>
/// <param name="Conteudo">As marcações que passam a valer.</param>
/// <param name="Mudou">Se o pedido alterou alguma resposta; sem mudança, nada se grava.</param>
public sealed record MudancaNoRascunho(ConteudoDoRascunho Conteudo, bool Mudou);

/// <summary>As marcações salvas de um cadastro, antes de a conferência ser concluída.</summary>
/// <param name="RascunhoId">O registro a que o conteúdo pertence.</param>
/// <param name="EscolhaDaListaId">A escolha da lista de conferência lida ao marcar; nula quando os itens são os do edital.</param>
/// <param name="Marcacoes">Só os itens marcados.</param>
public sealed record ConteudoDoRascunho(Guid RascunhoId, Guid? EscolhaDaListaId, IReadOnlyList<MarcacaoDoRascunho> Marcacoes)
{
    /// <summary>Os pedidos de reenvio ainda não entregues; só a pré-análise os tem.</summary>
    public IReadOnlyList<PedidoDoRascunho> Pedidos { get; init; } = [];

    public ParecerPreliminarDoRascunho? ParecerPreliminar { get; init; }

    public override string ToString() => nameof(ConteudoDoRascunho);

    /// <summary>
    /// As marcações na lista que vale agora. Depois de uma troca de lista, só ficam as dos itens que continuam iguais.
    /// </summary>
    /// <param name="escolhaDaListaId">A escolha que vale agora; nula quando os itens são os do edital.</param>
    /// <param name="chavesQueContinuam">Os itens que têm a mesma chave e o mesmo texto nas duas listas.</param>
    public ConteudoDoRascunho NaLista(Guid? escolhaDaListaId, IReadOnlyList<string> chavesQueContinuam)
    {
        ArgumentNullException.ThrowIfNull(chavesQueContinuam);
        return escolhaDaListaId == EscolhaDaListaId ? this : SoDe(chavesQueContinuam) with { EscolhaDaListaId = escolhaDaListaId };
    }

    /// <summary>
    /// Aplica um pedido de gravação parcial: o item omitido fica como está, a resposta nula desmarca e repetir a resposta já salva não
    /// muda nada. A marcação de item que quem grava não vê agora fica, porque a falta de permissão não a apaga; a de item que deixou de
    /// valer para o cadastro não é mantida.
    /// </summary>
    public Result<MudancaNoRascunho> Com(IReadOnlyList<MarcacaoInformada> mudancas, IReadOnlyList<string> chavesAplicaveis,
        IReadOnlyList<string> chavesOcultas, DateTimeOffset instante, IReadOnlyList<Guid> comprovantes)
    {
        ArgumentNullException.ThrowIfNull(mudancas);
        ArgumentNullException.ThrowIfNull(chavesOcultas);
        ArgumentNullException.ThrowIfNull(chavesAplicaveis);
        IReadOnlyList<FieldError> recusas = ConferenciaDasMarcacoes.ConferirMudancas(mudancas, chavesAplicaveis);
        if (recusas.Count > 0)
        {
            return Result<MudancaNoRascunho>.ValidationFailure(recusas);
        }

        return Result<MudancaNoRascunho>.Success(
            Aplicadas(mudancas, [.. chavesAplicaveis, .. chavesOcultas], instante, comprovantes));
    }

    private MudancaNoRascunho Aplicadas(IReadOnlyList<MarcacaoInformada> mudancas, IReadOnlyList<string> chavesMantidas,
        DateTimeOffset instante, IReadOnlyList<Guid> comprovantes)
    {
        MarcacaoInformada[] diferentes = [.. mudancas.Where(Difere)];
        ConteudoDoRascunho mantido = SoDe(chavesMantidas);
        // A retirada do item que deixou de valer também é mudança: sem gravá-la, a resposta antiga voltaria com ele.
        bool mudou = diferentes.Length > 0 || mantido.Marcacoes.Count != Marcacoes.Count;
        return new(mantido with { Marcacoes = mantido.Aplicar(diferentes, instante, comprovantes) }, mudou);
    }

    private ConteudoDoRascunho SoDe(IReadOnlyList<string> chaves) =>
        this with { Marcacoes = [.. Marcacoes.Where(marcacao => chaves.Contains(marcacao.Chave, StringComparer.Ordinal))] };

    private bool Difere(MarcacaoInformada mudanca) =>
        Marcacoes.FirstOrDefault(salva => string.Equals(salva.Chave, mudanca.Chave, StringComparison.Ordinal))?.Resposta
            != mudanca.RespostaReconhecida;

    private MarcacaoDoRascunho[] Aplicar(
        IReadOnlyList<MarcacaoInformada> diferentes, DateTimeOffset instante, IReadOnlyList<Guid> comprovantes) =>
        [
            .. Marcacoes.Where(salva => !diferentes.Any(mudanca => string.Equals(mudanca.Chave, salva.Chave, StringComparison.Ordinal))),
            .. diferentes.Where(static mudanca => mudanca.RespostaReconhecida is not null).Select(mudanca =>
                new MarcacaoDoRascunho(mudanca.Chave!, mudanca.RespostaReconhecida!.Value, instante, comprovantes)),
        ];
}
