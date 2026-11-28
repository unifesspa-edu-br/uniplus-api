namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Um item (dado coletado) lido do documento: o item que a leitura adotou, ou <see langword="null"/> quando a leitura o recusou,
/// com a posição dele na lista enviada, o código do dado, as recusas, no campo relativo ao item e já na forma do documento, e as regras lidas, que o grupo usa para identificar o candidato como membro. As opções
/// são partes à parte: a opção recusada não impede o item.
/// </summary>
internal sealed record ItemLido(
    FatoColetado? Item, int PosicaoNoDocumento, string? CodigoDoDado, IReadOnlyList<FieldError> Recusas, OpcoesLidas Opcoes, RegrasDoItemLidas Regras)
{
    /// <summary>O item que a leitura recusou deixa de ser declarado; o que depende dele não ganha causa nova.</summary>
    internal bool Recusado => Item is null;
}

/// <summary>As opções de um item que a leitura adotou, na ordem enviada, e as que recusou, cada uma com a posição enviada e a causa.</summary>
internal sealed record OpcoesLidas(IReadOnlyList<OpcaoDeclaradaFato> Adotadas, IReadOnlyList<RecusaDeUmaParte> Recusadas)
{
    internal static OpcoesLidas Nenhuma { get; } = new([], []);
}

/// <summary>A recusa de uma parte de uma lista: a posição dela na lista enviada, o código dela quando tem e a causa, no campo relativo à parte.</summary>
internal sealed record RecusaDeUmaParte(int PosicaoNoDocumento, string? Codigo, FieldError Causa);
