namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

public sealed class PublicoDeModalidadesDaEtapaTests
{
    private static readonly string[] Oferta = ["AC", "AC_PCD", "LB_PPI", "LB_PCD", "LB_Q", "LB_EP", "LI_PPI", "LI_PCD", "LI_EP", "LI_Q"];
    private static readonly Dictionary<string, DadoDoCandidatoCitado> Catalogo = new(StringComparer.Ordinal)
    {
        ["COR_RACA"] = Dado("COR_RACA", TipoDoDado.Opcao, FonteValoresDado.Catalogo, ["BRANCA", "PRETA", "PARDA", "AMARELA", "INDIGENA"]),
        ["PCD"] = Dado("PCD", TipoDoDado.SimOuNao),
        ["IDADE"] = Dado("IDADE", TipoDoDado.Numerico),
        ["MODALIDADE_CONVOCACAO"] = Dado("MODALIDADE_CONVOCACAO", TipoDoDado.Opcao, FonteValoresDado.Modalidade),
        ["MODALIDADE"] = Dado("MODALIDADE", TipoDoDado.Opcao, FonteValoresDado.Modalidade),
    };

    private static DadoDoCandidatoCitado Dado(string codigo, TipoDoDado tipo, FonteValoresDado? fonte = null, string[]? valores = null) =>
        new(new DadoDoCatalogo(codigo, codigo, tipo, QuantidadeDeValores.ValorUnico, OrigemDado.Calculado, "", fonte,
            EscopoDado.Candidato, true, [.. (valores ?? []).Select(static valor => new ValorDoCatalogo(valor, valor, true))], true),
            new CopiaDoItemNoCatalogo(OrigemValoresColeta.Catalogo, null, "", "", "", "", null));

    [Fact]
    public void Calcular_DadoAusenteDoCatalogo_NaoConsideraAlternativaPossivel() =>
        Calcular(Predicado([[("DESCONHECIDO", "VALOR")]])).Impossivel.Should().BeTrue();

    [Fact]
    public void Calcular_DadoDaModalidadeAusenteDoCatalogo_NaoConsideraAlternativaPossivel()
    {
        Dictionary<string, DadoDoCandidatoCitado> catalogo = new(Catalogo, StringComparer.Ordinal);
        catalogo.Remove("MODALIDADE_CONVOCACAO");
        PublicoDeModalidadesDaEtapa.Calcular(Predicado([[("MODALIDADE_CONVOCACAO", "LB_PPI")]]), Oferta,
            "MODALIDADE_CONVOCACAO", catalogo).Impossivel.Should().BeTrue();
    }

    [Fact]
    public void DadoDaModalidade_FaseAntesEDepoisDoResultadoFinal_EscolheDadoConhecido()
    {
        FaseCronograma inscricao = FaseDeTeste.Criar(1, "INSCRICAO");
        FaseCronograma resultado = FaseDeTeste.Criar(2, "RESULTADO_FINAL");
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string> { ["MODALIDADE_CONVOCACAO"] = "RESULTADO_FINAL" }, [],
            new Dictionary<string, IReadOnlyCollection<string>>());
        ConhecimentoDosDados conhecimento = new([], catalogo, [inscricao, resultado]);
        PublicoDeModalidadesDaEtapa.DadoDaModalidade(conhecimento, new PontoDeUso(inscricao, null)).Should().Be("MODALIDADE");
        PublicoDeModalidadesDaEtapa.DadoDaModalidade(conhecimento, new PontoDeUso(resultado, null)).Should().Be("MODALIDADE_CONVOCACAO");
    }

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
    public void Calcular_ValorDesativado_NaoConsideraValorAdmitido()
    {
        DadoDoCandidatoCitado cor = Catalogo["COR_RACA"];
        DadoDoCatalogo dado = cor.Dado with { Valores = [new("PRETA", "Preta", false), new("PARDA", "Parda", true)] };
        Dictionary<string, DadoDoCandidatoCitado> catalogo = new(Catalogo, StringComparer.Ordinal) { ["COR_RACA"] = cor with { Dado = dado } };
        PublicoDeModalidadesDaEtapa publico = PublicoDeModalidadesDaEtapa.Calcular(Predicado([[ ("COR_RACA", "PRETA") ]]), Oferta, "MODALIDADE", catalogo);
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
        PublicoDeModalidadesDaEtapa.Calcular(condicao, oferta ?? Oferta, dado, Catalogo);

    private static PredicadoDnf Predicado((string Dado, string Valor)[][] alternativas) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([.. alternativas.SelectMany((alternativa, indice) => alternativa.Select(item =>
            (indice, CondicaoDnf.Criar(item.Dado, Operador.Igual, JsonSerializer.SerializeToElement(item.Valor)).Value!)))]).Value!;
}
