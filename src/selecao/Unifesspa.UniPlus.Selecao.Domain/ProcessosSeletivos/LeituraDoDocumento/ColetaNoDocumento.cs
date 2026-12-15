namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Regras.Entradas;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um formulário como o documento o traz, copiado sem conferir regra, com a posição que tinha na lista enviada. O código do
/// formulário e a fase pela chave vão como foram escritos. O rótulo da consequência e o modelo de origem são só de leitura e não
/// entram. Páginas, itens, grupos e termos também levam a posição que tinham na lista enviada.
/// </summary>
public sealed record FormularioNoDocumento(
    int PosicaoNoDocumento,
    string? Codigo,
    string? FaseChave)
{
    /// <summary>Se o formulário é obrigatório; ausente é nulo, porque o domínio é que o recusa.</summary>
    public bool? Obrigatorio { get; init; }

    public string? Titulo { get; init; }

    public ConsequenciaDoDescumprimento? ConsequenciaDaFaltaDeEnvio { get; init; }

    public JanelaDeTempo? PrazoDeEnvio { get; init; }

    /// <summary>A chave da etapa que produz os dados do formulário, como foi escrita; ausente é nulo.</summary>
    public string? EtapaProdutoraChave { get; init; }

    public bool? PermiteEnviarComOCadastroEmAnalise { get; init; }

    /// <summary>As páginas na ordem do documento: a posição na lista é a ordem.</summary>
    public IReadOnlyList<PaginaNoDocumento> Paginas { get; init; } = [];

    public IReadOnlyList<ItemNoDocumento> Itens { get; init; } = [];

    public IReadOnlyList<GrupoNoDocumento> Grupos { get; init; } = [];

    /// <summary>Os termos exigidos na ordem do documento: a posição na lista é a ordem.</summary>
    public IReadOnlyList<TermoNoDocumento> Termos { get; init; } = [];
}

/// <summary>Uma página do formulário como o documento a traz; o tipo e o bloco de sistema vão como foram escritos, e o rótulo deles é só de leitura.</summary>
public sealed record PaginaNoDocumento(int PosicaoNoDocumento, string? Codigo, string? Tipo)
{
    public string? Bloco { get; init; }

    public string? Titulo { get; init; }

    public string? Descricao { get; init; }

    public string? Aviso { get; init; }

    /// <summary>As alternativas de condições em que a página aparece; nulo quer dizer que o documento não traz condição (aparece sempre), e a lista vazia nunca é verdadeira.</summary>
    public IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? Exibicao { get; init; }
}

/// <summary>Um termo exigido pelo formulário: o código dele no formulário, o código do termo e o número da versão, como foram escritos.</summary>
public sealed record TermoNoDocumento(int PosicaoNoDocumento, string? Codigo, string? TermoCodigo, string? VersaoNumero)
{
    public IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? Exibicao { get; init; }

    public ObrigatoriedadeNoDocumento? Obrigatoriedade { get; init; }
}

/// <summary>Uma opção declarada de um item, com o código e o rótulo como foram escritos; a posição na lista é a ordem.</summary>
public sealed record OpcaoNoDocumento(int PosicaoNoDocumento, string? Codigo, string? Rotulo);

/// <summary>As opções de um dado e as quantidades como vieram no documento.</summary>
public sealed record OpcoesDoDadoNoDocumento(int PosicaoNoDocumento, string? DadoCodigo, IReadOnlyList<OpcaoNoDocumento> Opcoes, int? QuantidadeMinimaDeEscolhas, int? QuantidadeMaximaDeEscolhas);
