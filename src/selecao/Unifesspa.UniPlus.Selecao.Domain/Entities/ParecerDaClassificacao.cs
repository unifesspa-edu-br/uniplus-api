namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O parecer que um integrante da banca assina sobre o resultado de uma inscrição num cálculo da classificação. A banca ratifica o cálculo
/// e não o contraria. Um parecer novo substitui o anterior, que nunca é alterado.
/// </summary>
public sealed class ParecerDaClassificacao : IForensicEntity
{
    private readonly List<ItemDescumpridoDoParecer> _itensDescumpridos = [];

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid ProcessoSeletivoId { get; private init; }

    /// <summary>A versão que o cálculo usou, e a que os itens do edital se referem.</summary>
    public Guid VersaoConfiguracaoId { get; private init; }

    public Guid BancaId { get; private init; }
    public Guid CalculoId { get; private init; }
    public string ItemDoEdital { get; private init; } = null!;
    public int CicloDoItem { get; private init; }
    public Guid InscricaoId { get; private init; }
    public SentidoDoMotivo Sentido { get; private init; }
    public Guid MotivoId { get; private init; }
    public TextoSensivelCifrado? TextoComplementar { get; private init; }
    public string DecididoPorConta { get; private init; } = null!;
    public string? DecididoPorNome { get; private init; }
    public DateTimeOffset DecididoEm { get; private init; }

    /// <summary>O parecer anterior da mesma inscrição, no mesmo item e ciclo; nulo no primeiro.</summary>
    public Guid? SubstituiId { get; private init; }

    public IReadOnlyCollection<ItemDescumpridoDoParecer> ItensDescumpridos => _itensDescumpridos.AsReadOnly();

    // Construtor de materialização do EF Core.
    private ParecerDaClassificacao()
    {
    }

    /// <summary>Se o parecer com este sentido pode ter texto complementar e itens do edital descumpridos.</summary>
    public static bool AdmiteTextoEItens(SentidoDoMotivo sentido) => sentido == SentidoDoMotivo.Desfavoravel;

    /// <summary>Se o parecer tem o sentido, o motivo e os itens do edital informados, sem considerar a ordem dos itens.</summary>
    public bool TemOMesmoSentidoMotivoEItens(SentidoDoMotivo sentido, Guid motivoId, ItensDoEditalDescumpridos itens)
    {
        ArgumentNullException.ThrowIfNull(itens);
        return Sentido == sentido && MotivoId == motivoId
            && _itensDescumpridos.Select(static descumprido => descumprido.Item).ToHashSet(StringComparer.Ordinal).SetEquals(itens.Itens);
    }

    /// <param name="pessoa">O que o mesmo cálculo concluiu sobre a inscrição; é daqui que sai o sentido do parecer.</param>
    /// <param name="substituiId">O parecer que este substitui; nulo no primeiro.</param>
    /// <exception cref="ArgumentException">A situação da pessoa é de outro cálculo, ou o parecer favorável tem texto ou itens.</exception>
    public static ParecerDaClassificacao Registrar(
        CalculoDaClassificacao calculo, SituacaoDaPessoaNoCalculo pessoa, Guid bancaId, ConteudoDoParecerDaClassificacao conteudo, AutoriaDoRegistro autoria, Guid? substituiId)
    {
        ArgumentNullException.ThrowIfNull(calculo);
        ArgumentNullException.ThrowIfNull(pessoa);
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(conteudo);
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentOutOfRangeException.ThrowIfEqual(autoria.RegistradoEm, default, nameof(autoria));
        ArgumentOutOfRangeException.ThrowIfEqual(substituiId, Guid.Empty);
        if (pessoa.CalculoId != calculo.Id)
            throw new ArgumentException("A situação da pessoa é de outro cálculo.", nameof(pessoa));
        if (conteudo.TemTextoOuItens && !AdmiteTextoEItens(pessoa.Sentido))
            throw new ArgumentException("O parecer favorável não admite texto complementar nem itens do edital.", nameof(conteudo));
        return new(calculo, pessoa, bancaId, conteudo, autoria, substituiId);
    }

    private ParecerDaClassificacao(
        CalculoDaClassificacao calculo, SituacaoDaPessoaNoCalculo pessoa, Guid bancaId, ConteudoDoParecerDaClassificacao conteudo, AutoriaDoRegistro autoria, Guid? substituiId)
    {
        (ProcessoSeletivoId, VersaoConfiguracaoId, BancaId) = (calculo.ProcessoSeletivoId, calculo.VersaoConfiguracaoId, bancaId);
        (CalculoId, ItemDoEdital, CicloDoItem) = (calculo.Id, calculo.ItemDoEdital, calculo.CicloDoItem);
        (InscricaoId, Sentido) = (pessoa.InscricaoId, pessoa.Sentido);
        (MotivoId, TextoComplementar) = (conteudo.MotivoId, conteudo.TextoComplementar);
        (DecididoPorConta, DecididoPorNome, DecididoEm) = (autoria.RegistradoPor, autoria.RegistradoPorNome, autoria.RegistradoEm);
        SubstituiId = substituiId;
        _itensDescumpridos.AddRange(conteudo.ItensDescumpridos.Itens.Select((item, indice) => ItemDescumpridoDoParecer.Registrar(this, indice + 1, item)));
    }
}
