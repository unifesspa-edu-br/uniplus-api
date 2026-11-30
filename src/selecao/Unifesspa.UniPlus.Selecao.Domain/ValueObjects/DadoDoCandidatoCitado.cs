namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// O dado do candidato que o documento cita, como o catálogo o tem no instante da leitura: o que as regras do formulário conferem
/// dele e o que o item copia dele. O tipo de campo que o item admite se deriva do dado, porque o documento não o traz.
/// </summary>
public sealed record DadoDoCandidatoCitado(DadoDoCatalogo Dado, CopiaDoItemNoCatalogo Copia)
{
    /// <summary>O único tipo de campo que o dado admite; nulo quando nenhum admite, e o item que o coleta não pode ser montado.</summary>
    public TipoDeCampo? TipoDeCampo => CoerenciaDoCampo.TipoDeCampoDoDado(Dado.Dominio, Dado.Cardinalidade, Dado.FonteValores);
}
