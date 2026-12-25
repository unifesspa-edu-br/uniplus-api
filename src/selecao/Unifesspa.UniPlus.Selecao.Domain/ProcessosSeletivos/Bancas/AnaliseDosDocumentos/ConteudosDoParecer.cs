namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que o parecer guarda cifrado sobre o cadastro inteiro.</summary>
/// <param name="ParecerId">O registro a que o conteúdo pertence.</param>
/// <param name="Deferida">Se o parecer defere o cadastro.</param>
/// <param name="MotivoId">O motivo do resultado; no ato individual, o do aceite, nulo quando há exigência não atendida.</param>
/// <param name="Texto">A justificativa do resultado; no ato individual, a do aceite, nula quando há exigência não atendida.</param>
public sealed record ConteudoDoParecer(Guid ParecerId, bool Deferida, Guid? MotivoId, string? Texto)
{
    /// <summary>Os itens do edital que o parecer de votação cita; vazia no ato individual, em que eles são de cada documento.</summary>
    public IReadOnlyList<string> ItensDoEdital { get; init; } = [];

    /// <summary>Se os dois dizem o mesmo. O identificador do registro e a ordem em que os itens do edital foram citados não são conteúdo.</summary>
    public bool DizOMesmoQue(ConteudoDoParecer outro)
    {
        ArgumentNullException.ThrowIfNull(outro);
        return SemRegistroNemItensDoEdital() == outro.SemRegistroNemItensDoEdital()
            && ItensDoEdital.Order(StringComparer.Ordinal).SequenceEqual(outro.ItensDoEdital.Order(StringComparer.Ordinal), StringComparer.Ordinal);
    }

    public override string ToString() => nameof(ConteudoDoParecer);

    private ConteudoDoParecer SemRegistroNemItensDoEdital() => this with { ParecerId = Guid.Empty, ItensDoEdital = Array.Empty<string>() };
}

/// <summary>O que o parecer guarda cifrado sobre um documento.</summary>
/// <param name="ItemDoParecerId">O registro a que o conteúdo pertence.</param>
/// <param name="Resultado">A decisão sobre o documento.</param>
/// <param name="MotivoId">O motivo de não aceitar; nulo no documento aceito.</param>
/// <param name="ItensDoEdital">Os itens do edital que o documento descumpre.</param>
/// <param name="Texto">A explicação de não aceitar; nula no documento aceito.</param>
/// <param name="Arquivos">A prova de quais arquivos foram analisados.</param>
public sealed record ConteudoDoItemDoParecer(
    Guid ItemDoParecerId,
    ResultadoDoItemDoParecer Resultado,
    Guid? MotivoId,
    IReadOnlyList<string> ItensDoEdital,
    string? Texto,
    ArquivosAnalisados Arquivos)
{
    /// <summary>A data em que o documento foi emitido; nula quando a exigência não a pede ou quem avalia não a informou.</summary>
    public required DateOnly? DataDeEmissao { get; init; }

    /// <summary>A data em que o documento vence; nula quando a exigência não a pede ou quem avalia não a informou.</summary>
    public required DateOnly? DataDeVencimento { get; init; }

    public override string ToString() => nameof(ConteudoDoItemDoParecer);
}

/// <summary>O que um registro guarda cifrado sobre a lista de conferência da banca.</summary>
/// <param name="RegistroId">O registro a que o conteúdo pertence.</param>
/// <param name="EscolhaDaListaId">
/// A escolha da lista que a unidade fez e que a pessoa leu; nula quando ela leu a lista do edital ou a análise não tinha lista.
/// </param>
/// <param name="Marcacoes">A chave e a resposta de cada item, na ordem da lista.</param>
public sealed record ConteudoDasMarcacoes(Guid RegistroId, Guid? EscolhaDaListaId, IReadOnlyList<MarcacaoConferida> Marcacoes)
{
    public override string ToString() => nameof(ConteudoDasMarcacoes);
}

/// <summary>O que a devolução guarda cifrado.</summary>
/// <param name="DevolucaoId">O registro a que o conteúdo pertence.</param>
/// <param name="Justificativa">O motivo de quem devolveu o cadastro.</param>
public sealed record ConteudoDaDevolucao(Guid DevolucaoId, TextoSensivel Justificativa);
