namespace Unifesspa.UniPlus.Selecao.ArchTests.Modelos;

/// <summary>Valor com construtor público e sem propriedade atribuível, para provar que a regra do construtor o reprova sozinha.</summary>
public sealed class ValorComSoConstrutorPublico
{
    public ValorComSoConstrutorPublico(string conteudo) => Conteudo = conteudo;

    public string Conteudo { get; }
}

/// <summary>Valor sem construtor público e com propriedade de atribuição pública, para provar que a regra da propriedade o reprova sozinha.</summary>
public sealed class ValorComSoPropriedadeAtribuivel
{
    private ValorComSoPropriedadeAtribuivel()
    {
    }

    public string Conteudo { get; set; } = string.Empty;

    public static ValorComSoPropriedadeAtribuivel Criar() => new();
}

/// <summary>Valor sem construtor público e com propriedade que aceita atribuição só na inicialização, para provar que a regra a reprova.</summary>
public sealed class ValorComSoPropriedadeDeInicializacao
{
    private ValorComSoPropriedadeDeInicializacao()
    {
    }

    public string Conteudo { get; init; } = string.Empty;

    public static ValorComSoPropriedadeDeInicializacao Criar() => new();
}
