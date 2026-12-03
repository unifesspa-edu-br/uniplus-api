namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Serializacao;

internal static class DocumentoDeIdentificacaoDaInscricao
{
    private const string Escolha = ConjuntoBasicoDaInscricao.DocumentoDeIdentificacao;
    private static readonly string[] DocumentosOferecidos = ["RG", "CIN"];
    internal static readonly string[] ItensCondicionadosAoSeletor =
    [
        Escolha, "RG_NUMERO", "RG_ORGAO_EMISSOR", "RG_ORGAO_EMISSOR_OUTRO", "RG_UF", "RG_DATA_EMISSAO",
        "PASSAPORTE_NUMERO", "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", "CIN_ORGAO_EMISSOR",
        "DOCUMENTO_IDENTIFICACAO_UF", "DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO", "CIN_TEM_DATA_DE_VALIDADE", "CIN_DATA_VALIDADE",
    ];
    private static readonly IReadOnlyList<RestricaoValorInput> DataPlausivel =
    [
        new(TipoRestricaoValor.FaixaDeData.Codigo(),
            DataMinima: new LimiteDeDataInput(RestricaoValorJson.AncoraEnvio, Anos: -120),
            DataMaxima: new LimiteDeDataInput(RestricaoValorJson.AncoraEnvio)),
    ];

    internal static IReadOnlyList<DadoColetadoInput> Itens { get; } =
    [
        Item(Escolha, "Documento de identificação", TipoDeCampo.EscolhaUnica, Brasileiro(),
            [new RestricaoValorInput(TipoRestricaoValor.OpcoesPermitidas.Codigo(), Entradas: [new OpcoesCondicionadasInput(DocumentosOferecidos)])]),
        Item("RG_NUMERO", "Número do RG", TipoDeCampo.Texto, Documento("RG")),
        Item("RG_ORGAO_EMISSOR", "Órgão emissor do RG", TipoDeCampo.EscolhaUnica, Documento("RG")),
        Item("RG_ORGAO_EMISSOR_OUTRO", "Nome do órgão emissor", TipoDeCampo.Texto,
            [[Condicao(Escolha, Operador.Igual, "RG"), Condicao("RG_ORGAO_EMISSOR", Operador.Igual, "OUTRO")]],
            [new RestricaoValorInput(TipoRestricaoValor.TamanhoTexto.Codigo(), Maximo: 60)]),
        Item("RG_UF", "UF de emissão do RG", TipoDeCampo.EscolhaUnica, Documento("RG")),
        Item("RG_DATA_EMISSAO", "Data de emissão do RG", TipoDeCampo.Data, Documento("RG"), DataPlausivel),
        Item("PASSAPORTE_NUMERO", "Número do passaporte", TipoDeCampo.Texto,
            [[Condicao("NACIONALIDADE", Operador.Igual, "ESTRANGEIRO")]]),
        Item("RNM_NUMERO", "Número do Registro Nacional Migratório (RNM)", TipoDeCampo.Texto,
            [[Condicao("NACIONALIDADE", Operador.Igual, "ESTRANGEIRO")]]),
        Item("CIN_ORGAO_EMISSOR", "Órgão emissor da CIN", TipoDeCampo.EscolhaUnica, Documento("CIN")),
        Item("DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", "Nome do órgão emissor", TipoDeCampo.Texto,
            [[Condicao(Escolha, Operador.Igual, "CIN"), Condicao("CIN_ORGAO_EMISSOR", Operador.Igual, "OUTRO")]],
            [new RestricaoValorInput(TipoRestricaoValor.TamanhoTexto.Codigo(), Maximo: 60)]),
        Item("DOCUMENTO_IDENTIFICACAO_UF", "UF de emissão do documento", TipoDeCampo.EscolhaUnica, Documento("CIN")),
        Item("DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO", "Data de emissão do documento", TipoDeCampo.Data, Documento("CIN"), DataPlausivel),
        Item("CIN_TEM_DATA_DE_VALIDADE", "A sua CIN tem data de validade?", TipoDeCampo.SimOuNao,
            [[Condicao(Escolha, Operador.Igual, "CIN"), Condicao("IDADE_NA_DATA_DO_ENVIO", Operador.MaiorIgual, 60)]],
            ajuda: "A CIN de quem tem 60 anos ou mais pode não ter data de validade."),
        Item("CIN_DATA_VALIDADE", "Data de validade da CIN", TipoDeCampo.Data,
            [[Condicao(Escolha, Operador.Igual, "CIN"), Condicao("IDADE_NA_DATA_DO_ENVIO", Operador.MenorIgual, 59)],
             [Condicao(Escolha, Operador.Igual, "CIN"), Condicao("IDADE_NA_DATA_DO_ENVIO", Operador.MaiorIgual, 60),
              Condicao("CIN_TEM_DATA_DE_VALIDADE", Operador.Igual, true)]]),
    ];

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Brasileiro() =>
        [[Condicao("NACIONALIDADE", Operador.Diferente, "ESTRANGEIRO")]];

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Documento(string valor) =>
        [[Condicao(Escolha, Operador.Igual, valor)]];

    private static CondicaoPrecondicaoInput Condicao(string dado, Operador operador, object valor) =>
        new(dado, operador.Codigo(), JsonSerializer.SerializeToElement(valor));

    private static DadoColetadoInput Item(string codigo, string rotulo, TipoDeCampo tipo,
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> exibicao,
        IReadOnlyList<RestricaoValorInput>? restricoes = null, string? ajuda = null,
        TipoObrigatoriedade obrigatoriedade = TipoObrigatoriedade.Sempre) =>
        new(codigo, 0, new ApresentacaoDoCampoInput(rotulo, tipo.Codigo(), ajuda),
            new RegrasDoCampoInput(new ObrigatoriedadeInput(obrigatoriedade.Codigo()), exibicao, restricoes));
}
