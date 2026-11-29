namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Serializacao;

internal static class DocumentoDeIdentificacaoDaInscricao
{
    private const string Escolha = ConjuntoBasicoDaInscricao.ItemComOpcoesConfiguraveis;
    private static readonly string[] ComNumero = ["CNH", "CARTEIRA_DE_TRABALHO", "CARTEIRA_CONSELHO_PROFISSIONAL", "IDENTIDADE_FUNCIONAL", "IDENTIDADE_MILITAR"];
    private static readonly string[] ComOrgao = ["CIN", "CNH", "CARTEIRA_DE_TRABALHO", "CARTEIRA_CONSELHO_PROFISSIONAL", "PASSAPORTE", "IDENTIDADE_FUNCIONAL", "IDENTIDADE_MILITAR"];
    private static readonly string[] ComUf = ["CIN", "CNH", "CARTEIRA_DE_TRABALHO", "CARTEIRA_CONSELHO_PROFISSIONAL", "IDENTIDADE_FUNCIONAL", "IDENTIDADE_MILITAR"];
    internal static readonly string[] ItensCondicionadosAoSeletor =
    [
        "RG_NUMERO", "RG_ORGAO_EMISSOR", "RG_ORGAO_EMISSOR_OUTRO", "RG_UF", "RG_DATA_EMISSAO",
        "PASSAPORTE_NUMERO", "DOCUMENTO_IDENTIFICACAO_NUMERO", "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR",
        "DOCUMENTO_IDENTIFICACAO_UF", "DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO", "CIN_VALIDADE_INDETERMINADA", "CIN_DATA_VALIDADE",
    ];
    private static readonly IReadOnlyList<RestricaoValorInput> DataPlausivel =
    [
        new(TipoRestricaoValor.FaixaDeData.Codigo(),
            DataMinima: new LimiteDeDataInput(RestricaoValorJson.AncoraEnvio, Anos: -120),
            DataMaxima: new LimiteDeDataInput(RestricaoValorJson.AncoraEnvio)),
    ];

    internal static IReadOnlyList<FatoColetadoInput> Itens { get; } =
    [
        Item(Escolha, "Documento de identificação", TipoDeCampo.EscolhaUnica, Brasileiro()),
        Item("RG_NUMERO", "Número do RG", TipoDeCampo.Texto, Documento("RG")),
        Item("RG_ORGAO_EMISSOR", "Órgão emissor do RG", TipoDeCampo.EscolhaUnica, Documento("RG")),
        Item("RG_ORGAO_EMISSOR_OUTRO", "Nome do órgão emissor", TipoDeCampo.Texto,
            [[Condicao(Escolha, Operador.Igual, "RG"), Condicao("RG_ORGAO_EMISSOR", Operador.Igual, "OUTRO")]],
            [new RestricaoValorInput(TipoRestricaoValor.TamanhoTexto.Codigo(), Maximo: 60)]),
        Item("RG_UF", "UF de emissão do RG", TipoDeCampo.EscolhaUnica, Documento("RG")),
        Item("RG_DATA_EMISSAO", "Data de emissão do RG", TipoDeCampo.Data, Documento("RG"), DataPlausivel),
        Item("PASSAPORTE_NUMERO", "Número do passaporte", TipoDeCampo.Texto,
            [[Condicao("NACIONALIDADE", Operador.Igual, "ESTRANGEIRO")], [Condicao(Escolha, Operador.Igual, "PASSAPORTE")]]),
        Item("RNM_NUMERO", "Número do Registro Nacional Migratório (RNM)", TipoDeCampo.Texto,
            [[Condicao("NACIONALIDADE", Operador.Igual, "ESTRANGEIRO")]]),
        Item("DOCUMENTO_IDENTIFICACAO_NUMERO", "Número do documento", TipoDeCampo.Texto, Documentos(ComNumero)),
        Item("DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", "Órgão emissor do documento", TipoDeCampo.Texto, Documentos(ComOrgao)),
        Item("DOCUMENTO_IDENTIFICACAO_UF", "UF de emissão do documento", TipoDeCampo.EscolhaUnica, Documentos(ComUf)),
        Item("DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO", "Data de emissão do documento", TipoDeCampo.Data, Documentos(ComOrgao), DataPlausivel),
        Item("CIN_VALIDADE_INDETERMINADA", "A validade da CIN é indeterminada?", TipoDeCampo.SimOuNao, Documento("CIN"), ajuda: "O número da CIN é o CPF."),
        Item("CIN_DATA_VALIDADE", "Data de validade da CIN", TipoDeCampo.Data,
            [[Condicao(Escolha, Operador.Igual, "CIN"), Condicao("CIN_VALIDADE_INDETERMINADA", Operador.Igual, false)]]),
    ];

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Brasileiro() =>
        [[Condicao("NACIONALIDADE", Operador.Diferente, "ESTRANGEIRO")]];

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Documento(string valor) =>
        [[Condicao(Escolha, Operador.Igual, valor)]];

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Documentos(string[] valores) =>
        [[Condicao(Escolha, Operador.AlgumDe, valores)]];

    private static CondicaoPrecondicaoInput Condicao(string fato, Operador operador, object valor) =>
        new(fato, operador.Codigo(), JsonSerializer.SerializeToElement(valor));

    private static FatoColetadoInput Item(string codigo, string rotulo, TipoDeCampo tipo,
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> exibicao,
        IReadOnlyList<RestricaoValorInput>? restricoes = null, string? ajuda = null) =>
        new(codigo, 0, new ApresentacaoDoCampoInput(rotulo, tipo.Codigo(), ajuda),
            new RegrasDoCampoInput(new ObrigatoriedadeInput(TipoObrigatoriedade.Sempre.Codigo()), exibicao, restricoes));
}
