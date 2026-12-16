namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class IdentidadeDaBanca : IParteDoProcesso
{
    public Guid Id { get; private init; }

    public ChaveLocal Chave { get; private init; }

    public LugarDaBanca Lugar { get; private init; }

    public Guid ProcessoSeletivoId { get; private set; }

    private readonly ListaDeItensDeConferenciaDaBanca _itensDeConferencia = [];
    private readonly ListaDeModalidadesDaBanca _modalidadesDaConvocacao = [];

    public IReadOnlyCollection<ItemDeConferencia> ItensDeConferencia => new System.Collections.ObjectModel.ReadOnlyCollection<ItemDeConferencia>(_itensDeConferencia);

    public IReadOnlyCollection<ModalidadeDaConvocacaoCopiada> ModalidadesDaConvocacao => new System.Collections.ObjectModel.ReadOnlyCollection<ModalidadeDaConvocacaoCopiada>(_modalidadesDaConvocacao);

    public bool FiltroDeModalidadesDeclarado { get; private set; }

    internal FiltroDeModalidades Filtro => FiltroDeModalidades.De(FiltroDeModalidadesDeclarado, _modalidadesDaConvocacao);

    private IdentidadeDaBanca() { }

    public void ConciliarDeclaracao(ConferenciaDaBancaDeclarada declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        _itensDeConferencia.Reconciliar([.. declaracao.Itens.Select(static (item, indice) =>
            ItemDeConferencia.Criar(item.Chave, item.Texto, indice + 1, item.Predicado))]);
        FiltroDeModalidadesDeclarado = declaracao.Modalidades is not null;
        _modalidadesDaConvocacao.Reconciliar(declaracao.Modalidades ?? []);
    }

    public ConferenciaDaBancaDeclarada ComoDeclarada() => new(
        Chave, FiltroDeModalidadesDeclarado ? [.. _modalidadesDaConvocacao.OrderBy(static modalidade => modalidade.Posicao)] : null, [.. _itensDeConferencia]);

    internal void RecopiarModalidades(IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada> vivas) =>
        _modalidadesDaConvocacao.RecopiarOrigens(vivas);

    internal static IdentidadeDaBanca Criar(Guid id, ChaveLocal chave, LugarDaBanca lugar) => new() { Id = id, Chave = chave, Lugar = lugar };

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) => ProcessoSeletivoId = processoSeletivoId;
}
