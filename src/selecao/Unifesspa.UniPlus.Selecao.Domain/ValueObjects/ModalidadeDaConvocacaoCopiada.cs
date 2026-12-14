namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma modalidade da convocação que a banca atende, copiada do cadastro no momento da declaração: o código, que o documento e o
/// edital publicado mostram, e o identificador de origem, que liga a cópia à modalidade do cadastro sem chave estrangeira entre
/// módulos. A linha é identificada pelo código dentro da banca; ao congelar, o identificador de origem é reconferido e recopiado.
/// </summary>
public sealed class ModalidadeDaConvocacaoCopiada
{
    /// <summary>O tamanho máximo do código, o mesmo da modalidade selecionada na distribuição de vagas.</summary>
    public const int ComprimentoMaximoDoCodigo = 60;

    public string Codigo { get; private init; } = string.Empty;

    public Guid OrigemId { get; private set; }

    public int Posicao { get; private set; }

    private ModalidadeDaConvocacaoCopiada() { }

    public static ModalidadeDaConvocacaoCopiada Criar(string codigo, Guid origemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        if (codigo.Length > ComprimentoMaximoDoCodigo)
        {
            throw new ArgumentOutOfRangeException(nameof(codigo), codigo.Length, "O código da modalidade excede o tamanho máximo.");
        }

        ArgumentOutOfRangeException.ThrowIfEqual(origemId, Guid.Empty);

        return new ModalidadeDaConvocacaoCopiada { Codigo = codigo, OrigemId = origemId };
    }

    internal void AssumirOrigem(ModalidadeDaConvocacaoCopiada declarada)
    {
        ArgumentNullException.ThrowIfNull(declarada);

        OrigemId = declarada.OrigemId;
    }

    internal void Posicionar(int posicao) => Posicao = posicao;
}
