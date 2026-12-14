namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um item que a banca de conferência verifica, na posição em que a declaração o lista. A chave identifica o item dentro da banca
/// e mantém a mesma linha ao editar o texto ou reordenar. As modalidades da convocação seguem a regra das bancas: sem declaração, o
/// item vale para todas as modalidades que a banca atende; declaradas, só para elas; declaradas e vazias, para nenhuma.
/// </summary>
public sealed class ItemDeConferencia
{
    /// <summary>O tamanho máximo do texto do item.</summary>
    public const int TextoMaxLength = 500;

    public Guid Id { get; private init; }

    public ChaveLocal Chave { get; private init; }

    public string Texto { get; private set; } = string.Empty;

    /// <summary>Posição do item na lista da banca, a partir de 1.</summary>
    public int Posicao { get; private set; }

    /// <summary>Se o item declarou as modalidades da convocação a que se aplica.</summary>
    public bool FiltroDeModalidadesDeclarado { get; private set; }

    private readonly ListaDeModalidadesDaBanca _modalidadesDaConvocacao = [];

    /// <summary>As modalidades da convocação a que o item se aplica, quando declaradas.</summary>
    public IReadOnlyCollection<ModalidadeDaConvocacaoCopiada> ModalidadesDaConvocacao => new System.Collections.ObjectModel.ReadOnlyCollection<ModalidadeDaConvocacaoCopiada>(_modalidadesDaConvocacao);

    internal FiltroDeModalidades Filtro => FiltroDeModalidades.De(FiltroDeModalidadesDeclarado, _modalidadesDaConvocacao);

    private ItemDeConferencia() { }

    /// <param name="modalidades">As modalidades declaradas; nula quando o item não declara o filtro.</param>
    public static ItemDeConferencia Criar(ChaveLocal chave, string texto, int posicao, IReadOnlyList<ModalidadeDaConvocacaoCopiada>? modalidades = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(chave.Valor, nameof(chave));
        ArgumentException.ThrowIfNullOrWhiteSpace(texto);
        if (texto.Length > TextoMaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(texto), texto.Length, "O texto do item de conferência excede o tamanho máximo.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(posicao, 1);

        ItemDeConferencia item = new() { Id = Guid.NewGuid(), Chave = chave, Texto = texto, Posicao = posicao };
        item.AssumirModalidades(modalidades);

        return item;
    }

    /// <summary>Assume a declaração que substitui este item: a mesma chave continua sendo a mesma linha.</summary>
    internal void Assumir(ItemDeConferencia declarado)
    {
        ArgumentNullException.ThrowIfNull(declarado);

        Texto = declarado.Texto;
        Posicao = declarado.Posicao;
        FiltroDeModalidadesDeclarado = declarado.FiltroDeModalidadesDeclarado;
        _modalidadesDaConvocacao.Reconciliar(declarado._modalidadesDaConvocacao);
    }

    internal void RecopiarModalidades(IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada> vivas) =>
        _modalidadesDaConvocacao.RecopiarOrigens(vivas);

    private void AssumirModalidades(IReadOnlyList<ModalidadeDaConvocacaoCopiada>? modalidades)
    {
        FiltroDeModalidadesDeclarado = modalidades is not null;
        _modalidadesDaConvocacao.Reconciliar(modalidades ?? []);
    }
}
