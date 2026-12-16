namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

public sealed class PublicoDeModalidadesDaEtapaTests
{
    private static readonly string[] Oferta = ["AC", "AC_PCD", "LB_PPI", "LB_PCD", "LB_Q", "LB_EP", "LI_PPI", "LI_PCD", "LI_EP", "LI_Q"];
    private static readonly Dictionary<string, DescritorDadoCandidato> Catalogo = new(StringComparer.Ordinal)
    {
        ["COR_RACA"] = DescritorDadoCandidato.Criar("COR_RACA", TipoDominioDado.CategoricoEstatico, ["BRANCA", "PRETA", "PARDA", "AMARELA", "INDIGENA"]).Value!,
        ["PCD"] = DescritorDadoCandidato.Criar("PCD", TipoDominioDado.Booleano, null).Value!,
        ["IDADE"] = DescritorDadoCandidato.Criar("IDADE", TipoDominioDado.Numerico, null).Value!,
        ["MODALIDADE_CONVOCACAO"] = DescritorDadoCandidato.Criar("MODALIDADE_CONVOCACAO", TipoDominioDado.CategoricoDinamico, null).Value!,
        ["MODALIDADE"] = DescritorDadoCandidato.Criar("MODALIDADE", TipoDominioDado.CategoricoDinamico, null).Value!,
    };
    private static readonly HashSet<string> Unicos = new(StringComparer.Ordinal) { "COR_RACA", "PCD", "IDADE", "MODALIDADE_CONVOCACAO" };
    private static readonly Dictionary<string, DominioDeValores> Dominios = new(StringComparer.Ordinal)
    {
        ["MODALIDADE_CONVOCACAO"] = DominioDeValores.Enumerado(Oferta),
        ["MODALIDADE"] = DominioDeValores.Enumerado(Oferta),
    };

    [Fact]
    public void Calcular_Heteroidentificacao_AlcancaSomenteModalidadesPpi()
    {
        PredicadoDnf condicao = Predicado([[("MODALIDADE_CONVOCACAO", "LB_PPI"), ("COR_RACA", "PRETA")],
            [("MODALIDADE_CONVOCACAO", "LB_PPI"), ("COR_RACA", "PARDA")],
            [("MODALIDADE_CONVOCACAO", "LI_PPI"), ("COR_RACA", "PRETA")],
            [("MODALIDADE_CONVOCACAO", "LI_PPI"), ("COR_RACA", "PARDA")]]);
        PublicoDeModalidadesDaEtapa publico = Calcular(condicao);
        publico.Modalidades.Should().Equal("LB_PPI", "LI_PPI");
        publico.Impossivel.Should().BeFalse();
    }

    [Fact]
    public void Calcular_Biopsicossocial_AlcancaTresModalidades()
    {
        PredicadoDnf condicao = Predicado([[ ("MODALIDADE_CONVOCACAO", "AC_PCD") ], [("MODALIDADE_CONVOCACAO", "LB_PCD")], [("MODALIDADE_CONVOCACAO", "LI_PCD")]]);
        Calcular(condicao).Modalidades.Should().Equal("AC_PCD", "LB_PCD", "LI_PCD");
    }

    [Fact]
    public void Calcular_AnaliseDocumentalExplicita_AlcancaTodaOferta()
    {
        PredicadoDnf condicao = Predicado([.. Oferta.Select(codigo => new[] { ("MODALIDADE_CONVOCACAO", codigo) })]);
        Calcular(condicao).Modalidades.Should().Equal(Oferta);
    }

    [Fact]
    public void Calcular_CoresIncompativeisNaMesmaAlternativa_EhImpossivel()
    {
        PublicoDeModalidadesDaEtapa publico = Calcular(Predicado([[("COR_RACA", "PRETA"), ("COR_RACA", "PARDA")]]));
        publico.Modalidades.Should().BeEmpty();
        publico.Impossivel.Should().BeTrue();
    }

    [Fact]
    public void Calcular_SomenteCor_AlcancaTodaOferta() =>
        Calcular(Predicado([[("COR_RACA", "PRETA")]])).Modalidades.Should().Equal(Oferta);

    [Fact]
    public void Calcular_ModalidadeForaDaOferta_EhImpossivel() =>
        Calcular(Predicado([[("MODALIDADE_CONVOCACAO", "OUTRA")]])).Impossivel.Should().BeTrue();

    [Fact]
    public void Calcular_OfertaEmOutraOrdem_PreservaOrdemDaOferta()
    {
        string[] oferta = ["LI_PPI", "AC", "LB_PPI"];
        PredicadoDnf condicao = Predicado([[("MODALIDADE_CONVOCACAO", "LB_PPI")], [("MODALIDADE_CONVOCACAO", "LI_PPI")]]);
        Calcular(condicao, oferta).Modalidades.Should().Equal("LI_PPI", "LB_PPI");
    }

    [Fact]
    public void Calcular_AlternativasSobrepostas_NaoRepeteModalidades() =>
        Calcular(Predicado([[("COR_RACA", "PRETA")], [("COR_RACA", "PARDA")]])).Modalidades.Should().Equal(Oferta);

    [Fact]
    public void Calcular_ModalidadeDaInscricao_UsaDadoInformado() =>
        Calcular(Predicado([[("MODALIDADE", "LB_PPI")]]), dado: "MODALIDADE").Modalidades.Should().Equal("LB_PPI");

    [Fact]
    public void Calcular_DadoNumericoValido_ConsideraAlternativaPossivel() =>
        Calcular(PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar("IDADE", Operador.MaiorIgual, JsonSerializer.SerializeToElement(18)).Value!)]).Value!).Modalidades.Should().Equal(Oferta);

    [Fact]
    public void Calcular_DadoNumericoComOperadorInvalido_NaoConsideraAlternativaPossivel() =>
        Calcular(PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar("IDADE", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "18" })).Value!)]).Value!).Impossivel.Should().BeTrue();

    [Fact]
    public void Calcular_ComparacoesBooleanasContraditorias_EhImpossivel()
    {
        CondicaoDnf sim = CondicaoDnf.Criar("PCD", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        CondicaoDnf nao = CondicaoDnf.Criar("PCD", Operador.Igual, JsonSerializer.SerializeToElement(false)).Value!;
        Calcular(PredicadoDnf.CriarDeCondicoesAgrupadas([(0, sim), (0, nao)]).Value!).Impossivel.Should().BeTrue();
    }

    [Fact]
    public void Calcular_DominioDinamicoDeValorUnico_UsaValoresAdmitidos()
    {
        PredicadoDnf condicao = Predicado([[("MODALIDADE_CONVOCACAO", "LB_PPI")]]);
        Calcular(condicao, dado: "MODALIDADE").Modalidades.Should().Equal(Oferta);
    }

    [Fact]
    public void Calcular_OperadorDeLista_UsaComparacaoExistente()
    {
        CondicaoDnf comparacao = CondicaoDnf.Criar("MODALIDADE_CONVOCACAO", Operador.NenhumDe,
            JsonSerializer.SerializeToElement(new[] { "AC", "AC_PCD" })).Value!;
        PredicadoDnf condicao = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, comparacao)]).Value!;
        Calcular(condicao).Modalidades.Should().Equal(Oferta.Skip(2));
    }

    private static PublicoDeModalidadesDaEtapa Calcular(PredicadoDnf condicao, IReadOnlyList<string>? oferta = null, string dado = "MODALIDADE_CONVOCACAO") =>
        PublicoDeModalidadesDaEtapa.Calcular(condicao, oferta ?? Oferta, dado, Catalogo, Unicos, Dominios);

    private static PredicadoDnf Predicado((string Dado, string Valor)[][] alternativas) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([.. alternativas.SelectMany((alternativa, indice) => alternativa.Select(item =>
            (indice, CondicaoDnf.Criar(item.Dado, Operador.Igual, JsonSerializer.SerializeToElement(item.Valor)).Value!)))]).Value!;
}
