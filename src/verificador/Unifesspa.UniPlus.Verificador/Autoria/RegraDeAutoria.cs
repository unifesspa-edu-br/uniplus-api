namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Xml;

/// <summary>O que fazer com um elemento ao copiar o XML.</summary>
internal enum TratamentoDoElemento
{
    Copiar = 1,

    /// <summary>O elemento sai com tudo que tem dentro.</summary>
    Retirar = 2,

    /// <summary>O texto do elemento passa por <see cref="RegraDeAutoria.Texto"/>.</summary>
    TratarTexto = 3,
}

/// <summary>
/// Diz onde está a autoria numa parte em XML. A mesma regra encontra, retira e, sobre o resultado, prova que não sobrou nada.
/// Guarda o ponto da leitura: cada leitura usa uma regra nova.
/// </summary>
internal abstract class RegraDeAutoria
{
    /// <summary>O que fica no lugar do nome onde o formato exige um.</summary>
    public const string AutorSemNome = "Autor";

    /// <param name="elemento">O leitor parado na abertura do elemento. A regra não avança a leitura.</param>
    public abstract TratamentoDoElemento Tratar(XmlReader elemento);

    /// <param name="atributo">O leitor parado num atributo do último elemento tratado.</param>
    /// <returns>O valor a gravar; nulo retira o atributo.</returns>
    public virtual string? Atributo(XmlReader atributo) => atributo.Value;

    public virtual string Texto(string atual) => atual;

    public static string SemNome(string atual) => string.IsNullOrWhiteSpace(atual) ? atual : AutorSemNome;
}
