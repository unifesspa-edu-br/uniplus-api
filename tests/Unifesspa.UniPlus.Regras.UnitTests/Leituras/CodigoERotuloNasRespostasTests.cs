namespace Unifesspa.UniPlus.Regras.UnitTests.Leituras;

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
        CodigoComRotulo<TipoRestricaoValor> tipo = restricao.ToDto().Tipo;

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
}
