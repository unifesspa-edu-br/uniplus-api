namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class IdentidadeDaBanca : IParteDoProcesso
{
    public Guid Id { get; private init; }

    public ChaveLocal Chave { get; private init; }

    public LugarDaBanca Lugar { get; private init; }

    public Guid ProcessoSeletivoId { get; private set; }

    public int? RetiradaNaVersao { get; private set; }

    /// <summary>A banca do edital ao lado da qual a unidade cadastrou esta; nula na banca que o próprio edital declara.</summary>
    public Guid? BancaDeOrigemId { get; private init; }

    private readonly ListaDeItensDeConferenciaDaBanca _itensDeConferencia = [];
    private readonly ListaDeModalidadesDaBanca _modalidadesDaConvocacao = [];

    public IReadOnlyCollection<ItemDeConferencia> ItensDeConferencia => [.. OrdemDaConfiguracao.ItensDeConferencia(_itensDeConferencia)];

    public IReadOnlyCollection<ModalidadeDaConvocacaoCopiada> ModalidadesDaConvocacao => [.. OrdemDaConfiguracao.ModalidadesDaConvocacao(_modalidadesDaConvocacao)];

    public bool FiltroDeModalidadesDeclarado { get; private set; }

    internal FiltroDeModalidades Filtro => FiltroDeModalidades.De(FiltroDeModalidadesDeclarado, _modalidadesDaConvocacao);

    private IdentidadeDaBanca() { }

    public bool EstaRetirada() => RetiradaNaVersao is not null;

    /// <summary>A banca foi cadastrada pela unidade, e o edital não a declara.</summary>
    public bool EhCadastradaPelaUnidade() => BancaDeOrigemId is not null;

    internal static IReadOnlyList<ChaveLocal> ChavesRetiradas(IEnumerable<IdentidadeDaBanca> identidades, LugarDaBanca lugar) =>
        [.. identidades.Where(banca => banca.Lugar == lugar && banca.EstaRetirada() && !banca.EhCadastradaPelaUnidade()).Select(static banca => banca.Chave)];

    public void RetirarNaVersao(int numero)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(numero);
        if (EstaRetirada())
        {
            throw new InvalidOperationException("A banca já foi retirada.");
        }

        RetiradaNaVersao = numero;
    }

    public void ConciliarDeclaracao(ConferenciaDaBancaDeclarada declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        _itensDeConferencia.Reconciliar([.. declaracao.Itens.Select(static (item, indice) =>
            ItemDeConferencia.Criar(item.Chave, item.Texto, indice + 1, item.Predicado))]);
        FiltroDeModalidadesDeclarado = declaracao.Modalidades is not null;
        _modalidadesDaConvocacao.Reconciliar(declaracao.Modalidades ?? []);
    }

    public ConferenciaDaBancaDeclarada ComoDeclarada() => new(
        Chave, FiltroDeModalidadesDeclarado ? [.. ModalidadesDaConvocacao] : null, [.. ItensDeConferencia]);

    internal void RecopiarModalidades(IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada> vivas) =>
        _modalidadesDaConvocacao.RecopiarOrigens(vivas);

    internal static IdentidadeDaBanca Criar(Guid id, ChaveLocal chave, LugarDaBanca lugar) => new() { Id = id, Chave = chave, Lugar = lugar };

    /// <summary>
    /// Cria a banca que a unidade cadastra ao lado de uma banca do edital, no mesmo processo e no mesmo lugar. As modalidades e os
    /// itens de conferência dela são os da origem, e por isso não se copiam.
    /// </summary>
    /// <exception cref="ArgumentException">A origem não está gravada num processo, foi retirada ou também foi cadastrada pela unidade.</exception>
    public static IdentidadeDaBanca CadastrarAoLadoDe(IdentidadeDaBanca origem)
    {
        ArgumentNullException.ThrowIfNull(origem);
        if (origem.ProcessoSeletivoId == Guid.Empty || origem.EstaRetirada() || origem.EhCadastradaPelaUnidade())
        {
            throw new ArgumentException("A origem deve ser uma banca que o edital declara e não retirou.", nameof(origem));
        }

        Guid id = Guid.CreateVersion7();
        ChaveLocal chave = ChaveLocal.Criar($"cadastrada_{id:N}").Value;
        return new() { Id = id, Chave = chave, Lugar = origem.Lugar, ProcessoSeletivoId = origem.ProcessoSeletivoId, BancaDeOrigemId = origem.Id };
    }

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) => ProcessoSeletivoId = processoSeletivoId;
}
