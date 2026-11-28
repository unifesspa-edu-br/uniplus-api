namespace Unifesspa.UniPlus.Regras.UnitTests.Leituras;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O tipo da restrição e o formato do campo saem nas respostas com o código e o rótulo do vocabulário:
/// o código é o contrato e o rótulo vem sempre do catálogo, nunca de texto escrito à mão.
/// </summary>
public sealed class CodigoERotuloNasRespostasTests
{
    public static TheoryData<RestricaoValor, string> RestricoesComSeuCodigo => new()
    {
        { RestricoesDeValor.Faixa(1m, 9m).Value!, "FAIXA_NUMERICA" },
        { RestricoesDeValor.Tamanho(1, 9).Value!, "TAMANHO_TEXTO" },
        { RestricoesDeValor.Opcoes([(null, ["A", "B"])]).Value!, "OPCOES_PERMITIDAS" },
        { RestricoesDeValor.DasRespostas(["ANTERIOR"]).Value!, "OPCOES_DAS_RESPOSTAS" },
        { RestricoesDeValor.DaUf(["NATURALIDADE_UF"]).Value!, "MUNICIPIOS_DA_UF" },
        { RestricoesDeValor.FaixaDeData(RestricoesDeValor.Limite("ENVIO", null, -18, 0).Value!, null).Value!, "FAIXA_DE_DATA" },
    };

    [Theory(DisplayName = "A restrição de cada tipo sai com o código do tipo e o rótulo do catálogo")]
    [MemberData(nameof(RestricoesComSeuCodigo))]
    public void ToDto_RestricaoDeCadaTipo_LevaOCodigoEORotuloDoCatalogo(RestricaoValor restricao, string codigo)
    {
        CodigoComRotulo<TipoRestricaoValor> tipo = restricao.ToDto(new QuantidadesDosDadosCitados(new Dictionary<string, QuantidadeDeValores> { ["ANTERIOR"] = QuantidadeDeValores.ValorUnico })).Tipo;

        tipo.Codigo.Should().Be(codigo);
        tipo.Rotulo.Should().Be(CatalogoDe<TipoRestricaoValor>.Todos().Single(c => c.Codigo == codigo).Rotulo);
    }

    [Theory(DisplayName = "O formato gravado sai com o código e o rótulo do catálogo")]
    [InlineData("LIVRE")]
    [InlineData("CPF")]
    [InlineData("EMAIL")]
    [InlineData("TELEFONE")]
    [InlineData("CEP")]
    [InlineData("NOME_PESSOA")]
    public void FormatoLido_CodigoDoCatalogo_LevaOCodigoEORotulo(string codigo)
    {
        CodigoComRotulo<FormatoTexto>? formato = LeituraDeRegras.FormatoLido(codigo);

        formato.Should().NotBeNull();
        formato!.Codigo.Should().Be(codigo);
        formato.Rotulo.Should().Be(CatalogoDe<FormatoTexto>.Todos().Single(c => c.Codigo == codigo).Rotulo);
    }

    [Fact(DisplayName = "O campo sem formato sai com o formato nulo")]
    public void FormatoLido_SemFormato_ENulo()
    {
        LeituraDeRegras.FormatoLido(null).Should().BeNull();
    }

    [Fact(DisplayName = "O formato gravado fora do vocabulário é defeito de leitura e não vira recusa")]
    public void FormatoLido_CodigoDesconhecido_Lanca()
    {
        Action ler = () => LeituraDeRegras.FormatoLido("FORMATO_FICTICIO");

        ler.Should().Throw<ArgumentException>();
    }

    public static TheoryData<TipoDeCampo, string> TiposDeCampoComSeuCodigo => new()
    {
        { TipoDeCampo.Numero, "NUMERO" },
        { TipoDeCampo.SimOuNao, "SIM_OU_NAO" },
        { TipoDeCampo.EscolhaUnica, "ESCOLHA_UNICA" },
        { TipoDeCampo.EscolhaMultipla, "ESCOLHA_MULTIPLA" },
        { TipoDeCampo.Texto, "TEXTO" },
        { TipoDeCampo.Data, "DATA" },
        { TipoDeCampo.Endereco, "ENDERECO" },
        { TipoDeCampo.Municipio, "MUNICIPIO" },
    };

    public static TheoryData<Obrigatoriedade, string> ObrigatoriedadesComSeuCodigo => new()
    {
        { Obrigatoriedade.Sempre, "SEMPRE" },
        { Obrigatoriedade.Nunca, "NUNCA" },
        { Obrigatoriedade.Quando(PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("ANTERIOR", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!), "QUANDO" },
    };

    public static TheoryData<BlocoSistema, string> BlocosComSeuCodigo => new()
    {
        { BlocoSistema.ComprovacaoDocumental, "COMPROVACAO_DOCUMENTAL" },
        { BlocoSistema.ModalidadesCalculadas, "MODALIDADES_CALCULADAS" },
        { BlocoSistema.RevisaoEAceite, "REVISAO_E_ACEITE" },
    };

    public static TheoryData<TipoPaginaFormulario, string> TiposDePaginaComSeuCodigo => new()
    {
        { TipoPaginaFormulario.Secao, "SECAO" },
        { TipoPaginaFormulario.Bloco, "BLOCO" },
    };

    [Theory(DisplayName = "O tipo de campo da apresentação sai com o código do tipo e o rótulo do catálogo")]
    [MemberData(nameof(TiposDeCampoComSeuCodigo))]
    public void ToDto_ApresentacaoDoCampo_LevaOCodigoEORotuloDoTipoDeCampo(TipoDeCampo tipoDeCampo, string codigo)
    {
        CodigoComRotulo<TipoDeCampo> tipo = new ApresentacaoDoCampo("Rótulo", tipoDeCampo).ToDto().TipoDeCampo;

        tipo.Codigo.Should().Be(codigo);
        tipo.Rotulo.Should().Be(CatalogoDe<TipoDeCampo>.Todos().Single(c => c.Codigo == codigo).Rotulo);
    }

    [Theory(DisplayName = "A obrigatoriedade de cada tipo vai à leitura com o código do tipo e o rótulo do catálogo")]
    [MemberData(nameof(ObrigatoriedadesComSeuCodigo))]
    public void ToDto_Obrigatoriedade_LevaOCodigoEORotuloDoTipo(Obrigatoriedade obrigatoriedade, string codigo)
    {
        CodigoComRotulo<TipoObrigatoriedade> tipo = obrigatoriedade.ToDto(new QuantidadesDosDadosCitados(new Dictionary<string, QuantidadeDeValores> { ["ANTERIOR"] = QuantidadeDeValores.ValorUnico })).Tipo;

        tipo.Codigo.Should().Be(codigo);
        tipo.Rotulo.Should().Be(CatalogoDe<TipoObrigatoriedade>.Todos().Single(c => c.Codigo == codigo).Rotulo);
    }

    [Theory(DisplayName = "O bloco do sistema sai com o código do bloco e o rótulo do catálogo")]
    [MemberData(nameof(BlocosComSeuCodigo))]
    public void BlocoLido_BlocoDoSistema_LevaOCodigoEORotulo(BlocoSistema bloco, string codigo)
    {
        CodigoComRotulo<BlocoSistema>? lido = LeituraDeRegras.BlocoLido(bloco);

        lido.Should().NotBeNull();
        lido!.Codigo.Should().Be(codigo);
        lido.Rotulo.Should().Be(CatalogoDe<BlocoSistema>.Todos().Single(c => c.Codigo == codigo).Rotulo);
    }

    [Fact(DisplayName = "A seção, que não tem bloco, sai com o bloco nulo")]
    public void BlocoLido_SemBloco_ENulo()
    {
        LeituraDeRegras.BlocoLido(null).Should().BeNull();
    }

    [Theory(DisplayName = "O tipo da página sai com o código do tipo e o rótulo do catálogo")]
    [MemberData(nameof(TiposDePaginaComSeuCodigo))]
    public void De_TipoDaPagina_LevaOCodigoEORotulo(TipoPaginaFormulario tipoDaPagina, string codigo)
    {
        CodigoComRotulo<TipoPaginaFormulario> tipo = CodigoComRotulo<TipoPaginaFormulario>.De(tipoDaPagina);

        tipo.Codigo.Should().Be(codigo);
        tipo.Rotulo.Should().Be(CatalogoDe<TipoPaginaFormulario>.Todos().Single(c => c.Codigo == codigo).Rotulo);
    }
}
