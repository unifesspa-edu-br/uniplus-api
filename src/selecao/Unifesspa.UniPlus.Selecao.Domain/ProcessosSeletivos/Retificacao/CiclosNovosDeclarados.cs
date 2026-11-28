namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os ciclos novos que o pedido de retificação declara, na ordem do pedido. A lista vazia é nenhum ciclo novo; o mesmo
/// item não se declara duas vezes.
/// </summary>
public sealed record CiclosNovosDeclarados
{
    private CiclosNovosDeclarados(IReadOnlyList<CicloNovoDeclarado> itens) => Itens = itens;

    public static CiclosNovosDeclarados Nenhum { get; } = new([]);

    public IReadOnlyList<CicloNovoDeclarado> Itens { get; }

    /// <summary>Recusa, acumulando, cada item que repete um anterior; a primeira ocorrência vale.</summary>
    public static Result<CiclosNovosDeclarados> Criar(IReadOnlyList<CicloNovoDeclarado> itens)
    {
        ArgumentNullException.ThrowIfNull(itens);

        FieldError[] recusas =
        [
            .. itens.Where((item, indice) => itens.Take(indice).Any(item.DeclaraOMesmoItemQue))
                .Select(static item => new FieldError(item.Caminho, new DomainError(
                    CodigosDeValidacao.Regra,
                    "O item repete outro ciclo novo do pedido: declare cada item uma só vez."))),
        ];

        return recusas.Length > 0
            ? Result<CiclosNovosDeclarados>.ValidationFailure(recusas)
            : Result<CiclosNovosDeclarados>.Success(new([.. itens]));
    }

    /// <summary>
    /// Os itens declarados que existem na versão publicada. O item que não existe fica de fora: a conferência do ciclo
    /// novo o recusa pela posição no pedido.
    /// </summary>
    public IReadOnlySet<IdentidadeDoItemDoEdital> ItensNaVersao(IReadOnlyCollection<FaseCronograma> fases, IReadOnlyCollection<EtapaProcesso> etapas)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(etapas);

        return Itens.Select(item => item.ItemNaVersao(fases, etapas)).OfType<IdentidadeDoItemDoEdital>().ToHashSet();
    }
}
