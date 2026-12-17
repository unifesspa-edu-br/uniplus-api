namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O valor que a leitura de um campo montou e as recusas que ela encontrou ao montá-lo.</summary>
internal sealed record ValorLido<T>(T Valor, IReadOnlyList<RecusaDaParte> Recusas);

/// <summary>
/// A recusa de uma parte da fase antes de a fase ter posição canônica: a parte pelo caminho relativo à fase (<c>produtos</c>,
/// <c>unidadeResponsavel</c>), o campo que a causa aponta, relativo à fase, a posição da parte no documento, a chave dela quando tem
/// e o erro. A parte do nível da lista (<see langword="null"/>) é a fase que a leitura não adotou. A posição nula quer dizer a recusa
/// da lista inteira, e não de um item dela.
/// </summary>
internal sealed record RecusaDaParte(string? Parte, string Campo, int? PosicaoNoDocumento, string? Chave, DomainError Erro);

/// <summary>
/// A fase que a leitura adotou, ou <see langword="null"/> quando a recusou, com a posição dela no documento, as recusas das partes e
/// os itens das listas que ficaram nela, cada um com a posição em que veio.
/// </summary>
internal sealed record FaseLida(
    FaseCronograma? Fase,
    int PosicaoNoDocumento,
    string Chave,
    IReadOnlyList<RecusaDaParte> Recusas,
    ItensAdotadosDaFase Itens)
{
    internal IReadOnlyList<string>? AssinantesNoDocumento { get; init; }
}

internal sealed record DeclaracaoDaFaseLida(
    DecisoesDeCronogramaDaFase Cronograma,
    PublicacoesDaFase Publicacoes,
    IReadOnlyList<BancaRequerida> Bancas,
    ItensAdotadosDaFase Itens,
    IReadOnlyList<RecusaDaParte> Recusas);

/// <summary>
/// Os produtos, as bancas e os procedimentos de recurso que a leitura manteve na fase, cada um com a posição em que veio no documento,
/// e os procedimentos escritos na regra de recurso, com os dados aceitos; nulos quando a fase não escreve regra de recurso.
/// </summary>
internal sealed record ItensAdotadosDaFase(
    IReadOnlyList<(ProdutoDaFase Item, int PosicaoNoDocumento)> Produtos,
    IReadOnlyList<(BancaRequerida Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)> Bancas,
    IReadOnlyList<(ProcedimentoDeRecursoDeclarado Item, int PosicaoNoDocumento)> Procedimentos,
    IReadOnlyList<ProcedimentoDeRecursoInformado>? ProcedimentosInformados)
{
    internal static ItensAdotadosDaFase Nenhum { get; } = new([], [], [], null);
}

/// <summary>
/// A regra de recurso que a leitura adotou, ou <see langword="null"/> quando recusou a regra inteira, os procedimentos que ficaram
/// nela e todos os procedimentos da regra escrita, com os dados aceitos, mesmo quando a regra foi recusada; nulos quando a fase não
/// escreve regra de recurso.
/// </summary>
internal sealed record RegraDeRecursoLida(
    RegraRecursoFase? Regra,
    IReadOnlyList<(ProcedimentoDeRecursoDeclarado Item, int PosicaoNoDocumento)> Procedimentos,
    IReadOnlyList<ProcedimentoDeRecursoInformado>? Informados)
{
    internal static RegraDeRecursoLida Nenhuma { get; } = new(null, [], null);
}

/// <summary>
/// As fases adotadas, na ordem canônica; o código e o id em memória da fase adotada por chave e as chaves das fases que a leitura
/// recusou, que as etapas e as exigências consultam para achar a fase que citam; e a origem que liga cada fase ao documento e guarda
/// as partes recusadas.
/// </summary>
internal sealed record FasesLidas(
    IReadOnlyList<FaseCronograma> Fases,
    IReadOnlyDictionary<string, string> CodigoPelaChave,
    IReadOnlyDictionary<string, Guid> IdPelaChave,
    IReadOnlySet<string> ChavesRecusadas,
    OrigemNoDocumento Origem)
{
    internal ConferenciasDasBancasPorChave ConferenciasDasBancas { get; init; } = new([]);
    internal IReadOnlyList<AssinantesDeFaseNaoAdotada> AssinantesDasFasesNaoAdotadas { get; init; } = [];
}

/// <summary>A identidade declarada, a localidade e a convenção de contagem, que ficam no cronograma, e as partes recusadas da identificação.</summary>
internal sealed record IdentificacaoLida(
    IdentidadeDoProcessoDeclarada Identidade,
    LocalidadeRegente? Localidade,
    ReferenciaRegra? AlgoritmoDeContagem,
    IReadOnlyList<ParteRecusada> PartesRecusadas);
