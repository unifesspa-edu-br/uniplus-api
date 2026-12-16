namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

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
        PredicadoDnf condicao = Predicado([[("MODALIDADE_CONVOCACAO", "AC_PCD")], [("MODALIDADE_CONVOCACAO", "LB_PCD")], [("MODALIDADE_CONVOCACAO", "LI_PCD")]]);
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
        PublicoDeModalidadesDaEtapa publico = PublicoDeModalidadesDaEtapa.Calcular(Predicado([[("COR_RACA", "PRETA")]]), Oferta, "MODALIDADE", catalogo);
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

    [Theory]
    [InlineData(Operador.MaiorIgual, 19, Operador.MenorIgual, 9)]
    [InlineData(Operador.Igual, 18, Operador.Diferente, 18)]
    [InlineData(Operador.Igual, 18, Operador.Igual, 19)]
    public void Calcular_ComparacoesNumericasIncompativeis_EhImpossivel(Operador primeiro, long valor, Operador segundo, long outroValor)
    {
        CondicaoDnf a = CondicaoDnf.Criar("IDADE", primeiro, JsonSerializer.SerializeToElement(valor)).Value!;
        CondicaoDnf b = CondicaoDnf.Criar("IDADE", segundo, JsonSerializer.SerializeToElement(outroValor)).Value!;
        Calcular(PredicadoDnf.CriarDeCondicoesAgrupadas([(0, a), (0, b)]).Value!).Impossivel.Should().BeTrue();
    }

    [Fact]
    public void Calcular_IntervaloNumericoInteiroTotalmenteExcluido_EhImpossivel()
    {
        CondicaoDnf[] condicoes = [Numero(Operador.MaiorIgual, 18), Numero(Operador.MenorIgual, 19),
            Numero(Operador.Diferente, 18), Numero(Operador.Diferente, 19)];
        Calcular(PredicadoDnf.CriarDeCondicoesAgrupadas([.. condicoes.Select(c => (0, c))]).Value!).Impossivel.Should().BeTrue();
    }

    [Fact]
    public void Calcular_IntervaloNumericoComValorNaoExcluido_AlcancaOferta()
    {
        CondicaoDnf[] condicoes = [Numero(Operador.MaiorIgual, 18), Numero(Operador.MenorIgual, 19), Numero(Operador.Diferente, 18)];
        Calcular(PredicadoDnf.CriarDeCondicoesAgrupadas([.. condicoes.Select(c => (0, c))]).Value!).Modalidades.Should().Equal(Oferta);
    }

    [Fact]
    public void Calcular_IntervaloNumericoNosExtremos_AlcancaOferta()
    {
        CondicaoDnf[] condicoes = [Numero(Operador.MaiorIgual, long.MinValue), Numero(Operador.MenorIgual, long.MaxValue), Numero(Operador.Diferente, 0)];
        Calcular(PredicadoDnf.CriarDeCondicoesAgrupadas([.. condicoes.Select(c => (0, c))]).Value!).Modalidades.Should().Equal(Oferta);
    }

    [Fact]
    public void Calcular_AlternativaNumericaImpossivel_ConsideraOutraAlternativa()
    {
        CondicaoDnf modalidade = CondicaoDnf.Criar("MODALIDADE_CONVOCACAO", Operador.Igual, JsonSerializer.SerializeToElement("AC")).Value!;
        PredicadoDnf condicao = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, Numero(Operador.MaiorIgual, 19)),
            (0, Numero(Operador.MenorIgual, 9)), (1, modalidade), (1, Numero(Operador.Igual, 18))]).Value!;
        Calcular(condicao).Modalidades.Should().Equal("AC");
    }

    [Fact]
    public void Calcular_ConjuntosDinamicosSemIntersecao_EhImpossivel()
    {
        CondicaoDnf algum = CondicaoDnf.Criar("MODALIDADE", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "AC", "LB_PPI" })).Value!;
        CondicaoDnf nenhum = CondicaoDnf.Criar("MODALIDADE", Operador.NenhumDe, JsonSerializer.SerializeToElement(new[] { "AC", "LB_PPI" })).Value!;
        Calcular(PredicadoDnf.CriarDeCondicoesAgrupadas([(0, algum), (0, nenhum)]).Value!).Impossivel.Should().BeTrue();
    }

    [Theory]
    [InlineData(Operador.Igual, Operador.Diferente)]
    [InlineData(Operador.Igual, Operador.NenhumDe)]
    [InlineData(Operador.AlgumDe, Operador.Diferente)]
    [InlineData(Operador.AlgumDe, Operador.NenhumDe)]
    public void Calcular_ValorMultivaloradoExigidoEExcluido_EhImpossivel(Operador exigido, Operador excluido)
    {
        CondicaoDnf a = ComparacaoDeModalidade(exigido, "AC");
        CondicaoDnf b = ComparacaoDeModalidade(excluido, "AC");
        CalcularComModalidadeMultivalorada(a, b).Impossivel.Should().BeTrue();
    }

    [Fact]
    public void Calcular_ValoresMultivaloradosDistintosExigidos_EhPossivel()
    {
        CondicaoDnf a = ComparacaoDeModalidade(Operador.Igual, "AC");
        CondicaoDnf b = ComparacaoDeModalidade(Operador.Igual, "LB_PPI");
        CalcularComModalidadeMultivalorada(a, b).Impossivel.Should().BeFalse();
    }

    [Fact]
    public void Calcular_ModalidadeMultivaloradaComExigenciasDistintas_AlcancaModalidadesExigidas()
    {
        CondicaoDnf a = ComparacaoDeModalidade(Operador.Igual, "AC");
        CondicaoDnf b = ComparacaoDeModalidade(Operador.Igual, "LB_PPI");
        CalcularComModalidadeMultivalorada("MODALIDADE", a, b).Modalidades.Should().Equal("AC", "LB_PPI");
    }

    [Fact]
    public void Calcular_AlgumMultivaloradoParcialmenteExcluido_AlcancaValorRestante()
    {
        CondicaoDnf algum = CondicaoDnf.Criar("MODALIDADE", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "AC", "LB_PPI" })).Value!;
        CondicaoDnf nenhum = ComparacaoDeModalidade(Operador.NenhumDe, "AC");
        PublicoDeModalidadesDaEtapa publico = CalcularComModalidadeMultivalorada("MODALIDADE", algum, nenhum);
        publico.Impossivel.Should().BeFalse();
        publico.Modalidades.Should().Equal("LB_PPI");
    }

    [Fact]
    public void Calcular_AlgumMultivaloradoInteiramenteExcluido_EhImpossivel() =>
        CalcularComModalidadeMultivalorada("MODALIDADE", ComparacaoDeModalidade(Operador.AlgumDe, "AC"),
            ComparacaoDeModalidade(Operador.NenhumDe, "AC")).Impossivel.Should().BeTrue();

    [Fact]
    public void Calcular_AlternativaMultivaloradaParcialmenteExcluida_CombinaComOutraAlternativa()
    {
        CondicaoDnf algum = CondicaoDnf.Criar("MODALIDADE", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "AC", "LB_PPI" })).Value!;
        CondicaoDnf nenhum = ComparacaoDeModalidade(Operador.NenhumDe, "AC");
        PredicadoDnf condicao = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, algum), (0, nenhum), (1, ComparacaoDeModalidade(Operador.Igual, "LI_PPI"))]).Value!;
        DadoDoCandidatoCitado modalidade = Catalogo["MODALIDADE"];
        Dictionary<string, DadoDoCandidatoCitado> catalogo = new(Catalogo, StringComparer.Ordinal)
        {
            ["MODALIDADE"] = modalidade with { Dado = modalidade.Dado with { Cardinalidade = QuantidadeDeValores.VariosValores } },
        };
        PublicoDeModalidadesDaEtapa.Calcular(condicao, Oferta, "MODALIDADE", catalogo).Modalidades.Should().Equal("LB_PPI", "LI_PPI");
    }

    private static CondicaoDnf ComparacaoDeModalidade(Operador operador, string valor) =>
        CondicaoDnf.Criar("MODALIDADE", operador, operador is Operador.AlgumDe or Operador.NenhumDe
            ? JsonSerializer.SerializeToElement(new[] { valor }) : JsonSerializer.SerializeToElement(valor)).Value!;

    private static PublicoDeModalidadesDaEtapa CalcularComModalidadeMultivalorada(params CondicaoDnf[] condicoes)
        => CalcularComModalidadeMultivalorada("MODALIDADE_CONVOCACAO", condicoes);

    private static PublicoDeModalidadesDaEtapa CalcularComModalidadeMultivalorada(string dado, params CondicaoDnf[] condicoes)
    {
        DadoDoCandidatoCitado modalidade = Catalogo["MODALIDADE"];
        Dictionary<string, DadoDoCandidatoCitado> catalogo = new(Catalogo, StringComparer.Ordinal)
        {
            ["MODALIDADE"] = modalidade with { Dado = modalidade.Dado with { Cardinalidade = QuantidadeDeValores.VariosValores } },
        };
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([.. condicoes.Select(c => (0, c))]).Value!;
        return PublicoDeModalidadesDaEtapa.Calcular(predicado, Oferta, dado, catalogo);
    }

    private static CondicaoDnf Numero(Operador operador, long valor) =>
        CondicaoDnf.Criar("IDADE", operador, JsonSerializer.SerializeToElement(valor)).Value!;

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
