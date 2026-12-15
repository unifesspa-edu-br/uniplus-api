namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Regras.Entradas;

/// <summary>
/// Um item (dado coletado) do formulário como o documento o traz, com o código do dado como foi escrito. O tipo de campo, a
/// classificação e a finalidade vêm do cadastro de dados do candidato e não entram. Itens e grupos de um formulário dividem a mesma
/// sequência de <c>ordem</c>.
/// </summary>
public sealed record ItemNoDocumento(int PosicaoNoDocumento, string? CodigoDoDado, string? PaginaCodigo, string? Ordem)
{
    public string? Rotulo { get; init; }

    public string? Ajuda { get; init; }

    public bool? PedirConfirmacao { get; init; }

    public ObrigatoriedadeNoDocumento? Obrigatoriedade { get; init; }

    public IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? Exibicao { get; init; }

    public IReadOnlyList<RestricaoDeValorNoDocumento> Restricoes { get; init; } = [];

    public ImpedimentoNoDocumento? Impedimento { get; init; }

    /// <summary>As opções declaradas do item na ordem do documento; vazio quando o documento não as traz.</summary>
    public IReadOnlyList<OpcaoNoDocumento> Opcoes { get; init; } = [];
}

/// <summary>Um grupo repetível de itens, com os subitens na ordem do documento. A <c>ordem</c> é a mesma sequência dos itens do formulário.</summary>
public sealed record GrupoNoDocumento(int PosicaoNoDocumento, string? Codigo, string? PaginaCodigo, string? Ordem)
{
    public string? Rotulo { get; init; }

    /// <summary>O mínimo e o máximo vão como o número foi escrito, sem converter; o que não cabe em inteiro é recusado pelo domínio, e o máximo nulo é sem teto.</summary>
    public string? Minimo { get; init; }

    public string? Maximo { get; init; }

    public bool? IncluiCandidato { get; init; }

    public IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? Exibicao { get; init; }

    public ObrigatoriedadeNoDocumento? Obrigatoriedade { get; init; }

    public IReadOnlyList<ItemNoDocumento> Subitens { get; init; } = [];
}

/// <summary>A obrigatoriedade como o documento a traz: o tipo como foi escrito e, para QUANDO, as alternativas de condições.</summary>
public sealed record ObrigatoriedadeNoDocumento(string? Tipo, IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? Quando);

/// <summary>A mensagem que impede o envio e as alternativas de condições em que vale, como foram escritas.</summary>
public sealed record ImpedimentoNoDocumento(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? Quando, string? Mensagem);

/// <summary>Uma restrição de valor como o documento a traz; só os parâmetros do tipo escrito vêm preenchidos. O rótulo do tipo é só de leitura.</summary>
public sealed record RestricaoDeValorNoDocumento(int PosicaoNoDocumento, string? Tipo)
{
    /// <summary>O mínimo como o número foi escrito no documento, sem converter; o que não cabe em decimal é recusado pelo domínio.</summary>
    public string? Minimo { get; init; }

    /// <summary>O máximo como o número foi escrito no documento, sem converter; o que não cabe em decimal é recusado pelo domínio.</summary>
    public string? Maximo { get; init; }

    public IReadOnlyList<EntradaDeOpcoesNoDocumento> Entradas { get; init; } = [];

    public IReadOnlyList<string> CodigosDosDados { get; init; } = [];

    public LimiteDeDataNoDocumento? DataMinima { get; init; }

    public LimiteDeDataNoDocumento? DataMaxima { get; init; }
}

/// <summary>Um conjunto de valores permitidos e as alternativas de condições em que vale; nulo quer dizer que vale sempre, e a lista vazia nunca é verdadeira.</summary>
public sealed record EntradaDeOpcoesNoDocumento(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? Quando, IReadOnlyList<string> Valores);

/// <summary>O limite de uma faixa de data: a referência (data fixa ou envio) e a data (AAAA-MM-DD) ou o deslocamento em anos e dias, como foram escritos.</summary>
public sealed record LimiteDeDataNoDocumento(string? ReferenciaDaData, string? Data, int? Anos, int? Dias);
