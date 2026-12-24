namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O parecer sobre os documentos de um cadastro: o de quem avalia, no ato individual, ou o parecer final de uma votação. Não se altera
/// nem se exclui: a correção é outro parecer, que substitui este.
/// </summary>
public sealed class ParecerDaBanca : IForensicEntity
{
    private readonly List<ItemDoParecer> _itens = [];
    private List<Guid> _comprovantesConferidos = [];

    public Guid Id { get; private init; }
    public Guid AvaliacaoId { get; private init; }

    /// <summary>A atribuição pela qual quem assina tinha o cadastro; nula no parecer final de votação.</summary>
    public Guid? AtribuicaoId { get; private init; }

    /// <summary>A votação encerrada que decidiu o cadastro; nula no ato individual.</summary>
    public Guid? VotacaoId { get; private init; }

    public Guid DesignacaoId { get; private init; }

    /// <summary>A ordem entre os pareceres da avaliação, a partir de 1.</summary>
    public int Numero { get; private init; }

    /// <summary>O parecer da mesma avaliação que este substitui, ou nulo no primeiro.</summary>
    public Guid? ParecerSubstituidoId { get; private init; }

    public string RegistradoPorEmissor { get; private init; } = null!;
    public string RegistradoPorContaId { get; private init; } = null!;
    public DateTimeOffset RegistradoEm { get; private init; }

    /// <summary>Os comprovantes de todos os envios que quem assina leu, inclusive os que não têm documento a decidir.</summary>
    public IReadOnlyList<Guid> ComprovantesConferidos => _comprovantesConferidos;

    /// <summary>Se quem assinou leu exatamente estes comprovantes, em qualquer ordem. Um envio novo lido faz o parecer ser outro.</summary>
    public bool LeuOsComprovantes(IReadOnlyCollection<Guid> comprovantes) =>
        _comprovantesConferidos.SequenceEqual(comprovantes.Distinct().Order());

    /// <summary>O <see cref="ConteudoDoParecer"/> cifrado.</summary>
    public ConteudoCifradoDoParecer Conteudo { get; private init; } = null!;

    /// <summary>O <see cref="ConteudoDasMarcacoes"/> cifrado, gravado mesmo quando a lista não tem item.</summary>
    public ConteudoCifradoDasMarcacoes Marcacoes { get; private init; } = null!;

    public IReadOnlyCollection<ItemDoParecer> Itens => _itens.AsReadOnly();

    private ParecerDaBanca() { }

    /// <summary>O registro do parecer de quem tem o cadastro; <see cref="AvaliacaoDaConvocacao.Concluir"/> o torna o parecer vigente.</summary>
    /// <param name="avaliacao">A avaliação, com a atribuição vigente.</param>
    /// <param name="quemAvalia">A pessoa que assina o parecer.</param>
    /// <param name="conferido">O parecer que passou por todas as conferências.</param>
    /// <param name="cifrado">O conteúdo do mesmo parecer, já cifrado.</param>
    /// <param name="comprovantes">Os comprovantes de todos os envios lidos, entre eles os dos documentos decididos.</param>
    /// <param name="substituido">O último parecer registrado para a avaliação, ou nulo quando este é o primeiro.</param>
    /// <param name="instante">O instante do registro.</param>
    public static ParecerDaBanca Registrar(AvaliacaoDaConvocacao avaliacao, PessoaDaBanca quemAvalia, ParecerConferido conferido,
        ParecerCifrado cifrado, IReadOnlyCollection<Guid> comprovantes, ParecerDaBanca? substituido, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(quemAvalia);
        ArgumentNullException.ThrowIfNull(conferido);
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        ConferirConteudo(conferido, cifrado);
        ConferirComprovantes(cifrado, comprovantes);
        Assinatura assinatura = new(avaliacao.Id, avaliacao.DesignacaoId ?? throw SemAtribuicao(), quemAvalia,
            avaliacao.AtribuicaoVigenteId ?? throw SemAtribuicao(), VotacaoId: null);
        ParecerDaBanca parecer = Assinado(assinatura, cifrado, comprovantes, substituido, instante);
        parecer._itens.AddRange(conferido.Itens.Select(decisao =>
            ItemDoParecer.Do(parecer.Id, decisao.Item, cifrado.Itens.Single(item => item.ItemId == decisao.Item.ItemId))));
        return parecer;
    }

    /// <summary>O registro do parecer final de uma votação; <see cref="AvaliacaoDaConvocacao.ConcluirPelaVotacao"/> o torna o vigente.</summary>
    /// <param name="votacao">A votação encerrada que decidiu o cadastro.</param>
    /// <param name="designacao">A designação de quem assina.</param>
    /// <param name="cifrado">O conteúdo do parecer, já cifrado, sem decisão por documento.</param>
    /// <param name="comprovantes">Os comprovantes de todos os envios que quem assina leu.</param>
    /// <param name="substituido">O último parecer registrado para a avaliação, ou nulo quando este é o primeiro.</param>
    /// <param name="instante">O instante do registro.</param>
    public static ParecerDaBanca DaVotacao(VotacaoDaAvaliacao votacao, DesignacaoNaBanca designacao, ParecerCifrado cifrado,
        IReadOnlyCollection<Guid> comprovantes, ParecerDaBanca? substituido, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(votacao);
        ArgumentNullException.ThrowIfNull(designacao);
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        ArgumentOutOfRangeException.ThrowIfEqual(cifrado.Id, Guid.Empty, nameof(cifrado));
        ArgumentOutOfRangeException.ThrowIfNotEqual(cifrado.Itens.Count, 0, nameof(cifrado));
        ConferirComprovantes(cifrado, comprovantes);
        Assinatura assinatura = new(votacao.AvaliacaoId, designacao.Id, designacao.Pessoa, AtribuicaoId: null, votacao.Id);
        return Assinado(assinatura, cifrado, comprovantes, substituido, instante);
    }

    private static ParecerDaBanca Assinado(Assinatura assinatura, ParecerCifrado cifrado, IReadOnlyCollection<Guid> comprovantes,
        ParecerDaBanca? substituido, DateTimeOffset instante) => new()
        {
            Id = cifrado.Id,
            AvaliacaoId = assinatura.AvaliacaoId,
            AtribuicaoId = assinatura.AtribuicaoId,
            VotacaoId = assinatura.VotacaoId,
            DesignacaoId = assinatura.DesignacaoId,
            Numero = (substituido?.Numero ?? 0) + 1,
            ParecerSubstituidoId = substituido?.Id,
            RegistradoPorEmissor = assinatura.Pessoa.Emissor,
            RegistradoPorContaId = assinatura.Pessoa.ContaId,
            RegistradoEm = JanelaDeTempo.EmUtc(instante)!.Value,
            Conteudo = cifrado.Conteudo,
            Marcacoes = cifrado.Marcacoes,
            _comprovantesConferidos = [.. comprovantes.Distinct().Order()],
        };

    private static void ConferirConteudo(ParecerConferido conferido, ParecerCifrado cifrado)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(cifrado.Id, Guid.Empty, nameof(cifrado));
        bool mesmosDocumentos = conferido.Itens.Select(static decisao => decisao.Item.ItemId).Order()
            .SequenceEqual(cifrado.Itens.Select(static item => item.ItemId).Order());
        if (!mesmosDocumentos)
        {
            throw new ArgumentException("O conteúdo cifrado não é o do parecer conferido.", nameof(cifrado));
        }
    }

    private static void ConferirComprovantes(ParecerCifrado cifrado, IReadOnlyCollection<Guid> comprovantes)
    {
        ArgumentNullException.ThrowIfNull(comprovantes);
        ArgumentOutOfRangeException.ThrowIfZero(comprovantes.Count, nameof(comprovantes));
        bool faltaODeAlgumDocumento = cifrado.Itens.Any(item => !comprovantes.Contains(item.ComprovanteId));
        if (faltaODeAlgumDocumento || comprovantes.Contains(Guid.Empty))
        {
            throw new ArgumentException("Os comprovantes lidos não incluem o de cada documento decidido.", nameof(comprovantes));
        }
    }

    private static InvalidOperationException SemAtribuicao() => new("O parecer exige que o cadastro esteja com uma pessoa avaliadora.");

    // Quem assina e o que lhe permite assinar: a atribuição, no ato individual, ou a votação, na banca que vota. Sempre um dos dois.
    private sealed record Assinatura(
        Guid AvaliacaoId, Guid DesignacaoId, PessoaDaBanca Pessoa, Guid? AtribuicaoId, Guid? VotacaoId);
}
