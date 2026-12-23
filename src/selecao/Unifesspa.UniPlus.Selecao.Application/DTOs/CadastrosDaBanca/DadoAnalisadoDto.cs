namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

/// <summary>Um dado que a etapa da banca analisa, declarado pela pessoa candidata ou calculado pelo sistema.</summary>
/// <param name="DadoCodigo">O código do dado.</param>
/// <param name="Rotulo">O rótulo do campo no formulário ou, no dado calculado, o nome dele.</param>
/// <param name="Descricao">O que o dado significa.</param>
/// <param name="Tipo">A forma do valor.</param>
/// <param name="Componente">Como exibir o valor.</param>
/// <param name="SemAcesso">Se quem consulta não pode ver o valor; quando falso e sem valor, a pergunta não foi respondida.</param>
/// <param name="Valor">O valor, na forma que o tipo define; o CPF sai completo, como «999.999.999-99».</param>
public sealed record DadoAnalisadoDto(
    string DadoCodigo,
    string Rotulo,
    string Descricao,
    CodigoComRotulo<FormaDoValorDoItem> Tipo,
    CodigoComRotulo<ExibicaoDoValorDoItem> Componente,
    bool SemAcesso,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description(DescricaoDoValorDoItem.Texto + " O CPF sai completo, como «999.999.999-99». Ausente também quando `semAcesso` é verdadeiro.")]
    JsonElement? Valor)
{
    /// <summary>
    /// Os pedidos de reenvio entregues à pessoa sobre o dado, do mais recente ao mais antigo. Só os da própria pré-análise ou da que o edital
    /// liga a esta análise.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PedidoDeReenvioDoItemDto>? PedidosDeReenvio { get; init; }

    // A impressão padrão do registro levaria o valor aos logs.
    public override string ToString() => nameof(DadoAnalisadoDto);
}
