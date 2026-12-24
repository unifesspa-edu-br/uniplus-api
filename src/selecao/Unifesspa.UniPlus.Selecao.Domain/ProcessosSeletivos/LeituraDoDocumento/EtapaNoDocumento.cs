namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma etapa de avaliação como o documento a traz. A posição é a da etapa na lista enviada, e a ordem dela é essa posição mais 1: o
/// documento não tem <c>ordem</c>. A chave é a que o autor escolheu e as outras partes citam. O período próprio ausente quer dizer
/// que a etapa segue o da fase.
/// </summary>
public sealed record EtapaNoDocumento(
    int PosicaoNoDocumento,
    string Chave,
    IdentificacaoDaEtapaNoDocumento Identificacao,
    AvaliacaoDaEtapaNoDocumento Avaliacao,
    JanelaDeTempo Janela,
    IReadOnlyList<BancaNoDocumento> Bancas)
{
    /// <summary>Condição que decide quem passa pela etapa; ausente quando não declarada.</summary>
    public IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? CondicaoDoPublico { get; init; }

    /// <summary>O código da unidade que cuida das bancas da etapa, como foi escrito; ausente quando não declarada.</summary>
    public string? UnidadeDasBancasCodigo { get; init; }

    /// <summary>Os atos que a etapa publica, cada um com o papel; o campo ausente é a lista vazia.</summary>
    public IReadOnlyList<ProdutoNoDocumento> PublicacoesPrevistas { get; init; } = [];

    /// <summary>Os tipos de decisão que a etapa declara produzir, como foram escritos; ausente é nulo.</summary>
    public IReadOnlyList<string?>? TiposDeDecisao { get; init; }

    /// <summary>A regra de divisão de votos, como foi escrita; ausente é nulo, e o código desconhecido é recusado na leitura.</summary>
    public string? RegraDeDivisaoDeVotos { get; init; }

    /// <summary>Os prazos de recurso que a etapa abre, na ordem do documento; o campo ausente é a lista vazia.</summary>
    public IReadOnlyList<RecursoDaEtapaNoDocumento> Recursos { get; init; } = [];

    /// <summary>As chaves da pré-análise como foram escritas; nenhuma ausente é <see cref="VinculosDaPreAnalise.Nenhum"/>.</summary>
    public VinculosDaPreAnalise Vinculos { get; init; } = VinculosDaPreAnalise.Nenhum;
}

/// <summary>
/// O que identifica a etapa e decide a nota dela, como o documento traz: o tipo de etapa pelo código do catálogo e a fase pela chave
/// que o documento declarou para ela. O que o documento não traz é nulo.
/// </summary>
public sealed record IdentificacaoDaEtapaNoDocumento(
    string? Nome,
    string? TipoEtapaCodigo,
    string? FaseChave,
    CaraterEtapa? Carater,
    decimal? Peso,
    decimal? NotaMinima);

/// <summary>Como a nota da etapa é lançada e de que itens e níveis ela se compõe, como o documento traz.</summary>
public sealed record AvaliacaoDaEtapaNoDocumento(
    ReferenciaDeRegraNoDocumento? RegraDeApuracao,
    FormaDeAvaliacao? Forma,
    decimal? NotaMaxima,
    decimal? PassoDoLancamento,
    IReadOnlyList<ItemDeAvaliacaoNoDocumento> Itens,
    IReadOnlyList<NivelDeAtendimentoNoDocumento> Niveis);

/// <summary>Um item de avaliação, com a posição dele na lista enviada e a chave que o documento declarou.</summary>
public sealed record ItemDeAvaliacaoNoDocumento(int PosicaoNoDocumento, string Chave, string? Rotulo, decimal? PontuacaoMaxima);

/// <summary>Um nível da escala de atendimento, com a posição dele na lista enviada e a chave que o documento declarou.</summary>
public sealed record NivelDeAtendimentoNoDocumento(int PosicaoNoDocumento, string Chave, string? Rotulo, decimal? Fracao);

/// <summary>
/// Um prazo de recurso da etapa, com a posição dele na lista enviada: a regra, com o resultado preliminar de referência, os
/// parâmetros e os procedimentos.
/// </summary>
public sealed record RecursoDaEtapaNoDocumento(
    int PosicaoNoDocumento,
    RegraDeRecursoNoDocumento Regra);
