namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.NotaDaOferta;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EscolhaDaEdicaoDoEnemTests
{
    private static readonly Guid Etapa = Guid.CreateVersion7();
    private static readonly PrecisaoDaNotaDoEdital DuasCasas = new(RegraDeArredondamentoDaNota.Truncar, 2);

    // Na ordem: linguagens, matemática, ciências humanas, ciências da natureza e redação.
    private static readonly string[] OrdemDasAreas =
        [AreaDoEnem.Linguagens, AreaDoEnem.Matematica, AreaDoEnem.CienciasHumanas, AreaDoEnem.CienciasDaNatureza, AreaDoEnem.Redacao];
    private static readonly decimal[] PesosIguais = [2m, 2m, 2m, 2m, 2m];
    private static readonly decimal[] PesosDaAreaTecnologica = [1.5m, 2.5m, 1.5m, 2.5m, 2m];
    private static readonly decimal[] PesosDaAreaHumanistica = [2.5m, 1.5m, 2.5m, 1.5m, 2m];

    private static readonly RegraEliminacao Corte =
        Regra(RegraDeEliminacaoPorCalculo.CorteEmAreaDoEnem, new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400));
    private static readonly RegraEliminacao Falta =
        Regra(RegraDeEliminacaoPorCalculo.FaltaEmDiaDeProvaDoEnem, new ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem());
    private static readonly RegraEliminacao Zero =
        Regra(RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem, new ParametrosEliminacaoPorZeroEmAreaDoEnem());

    [Fact(DisplayName = "Helena usa edições diferentes em cada opção, e as duas são calculadas para as duas")]
    public void Escolher_PesosDiferentes_CadaOfertaUsaASuaEdicao()
    {
        decimal[] notasDe2024 = [600m, 800m, 600m, 800m, 700m];
        decimal[] notasDe2025 = [750m, 600m, 800m, 600m, 700m];

        ResultadoDaEscolhaDaEdicao primeira = EscolhaDaEdicaoDoEnem.Escolher(
            Regras(), [Edicao(2024, PesosDaAreaTecnologica, notasDe2024), Edicao(2025, PesosDaAreaTecnologica, notasDe2025)], null);
        ResultadoDaEscolhaDaEdicao segunda = EscolhaDaEdicaoDoEnem.Escolher(
            Regras(), [Edicao(2024, PesosDaAreaHumanistica, notasDe2024), Edicao(2025, PesosDaAreaHumanistica, notasDe2025)], null);

        primeira.Comparadas.Select(static c => c.ValorComparado).Should().Equal(720.00m, 672.50m);
        AnoUsado(primeira).Should().Be(2024);
        segunda.Comparadas.Select(static c => c.ValorComparado).Should().Equal(680.00m, 707.50m);
        AnoUsado(segunda).Should().Be(2025);
        primeira.Usada!.Motivo.Should().Be(MotivoDaEscolhaDaEdicao.MaiorNota);
    }

    [Fact(DisplayName = "As três edições são comparadas, e vale a de maior nota")]
    public void Escolher_TresEdicoes_NenhumaEIgnorada()
    {
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(Regras(), [ComNota(2024, 600m), ComNota(2025, 710m), ComNota(2026, 650m)], null);

        resultado.Comparadas.Select(static c => c.ValorComparado).Should().Equal(600m, 710m, 650m);
        AnoUsado(resultado).Should().Be(2025);
    }

    [Fact(DisplayName = "A edição de maior média eliminada pelo corte cede à válida e guarda o valor e a causa")]
    public void Escolher_MaiorMediaEliminada_UsaAValida()
    {
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(
            Regras(Corte), [ComNota(2024, 600m), Edicao(2025, PesosIguais, [900m, 900m, 900m, 900m, 399m])], null);

        AnoUsado(resultado).Should().Be(2024);
        resultado.Usada!.Motivo.Should().Be(MotivoDaEscolhaDaEdicao.SoUmaEdicaoValida);
        resultado.Comparadas[1].Valida.Should().BeFalse();
        resultado.Comparadas[1].ValorComparado.Should().Be(799.80m);
        resultado.Comparadas[1].Eliminacoes.Should().Equal(new EliminacaoAtingida(0, Corte.Regra, Corte.Parametros));
    }

    [Fact(DisplayName = "Leandro empata na nota e usa a edição de maior redação")]
    public void Escolher_EmpateNaNota_DesempataPelaAreaDoEdital()
    {
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(Regras(), [
            Edicao(2024, PesosIguais, [685m, 685m, 685m, 685m, 760m]),
            Edicao(2025, PesosIguais, [705m, 705m, 705m, 705m, 680m]),
        ], null);

        AnoUsado(resultado).Should().Be(2024);
        resultado.Usada!.Motivo.Should().Be(MotivoDaEscolhaDaEdicao.DesempatePorArea);
        resultado.Usada.AreaQueDecidiu.Should().Be(AreaDoEnem.Redacao);
    }

    [Fact(DisplayName = "O empate depois da precisão, e não a média exata, leva ao desempate")]
    public void Escolher_DiferencaAlemDaPrecisao_ContaComoEmpate()
    {
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(Regras(), [ComMedia(2024, 7101.24m, 10m), ComMedia(2026, 7101.23m, 10m)], null);

        resultado.Comparadas.Select(static c => c.ValorComparado).Should().Equal(710.12m, 710.12m);
        AnoUsado(resultado).Should().Be(2026);
        resultado.Usada!.Motivo.Should().Be(MotivoDaEscolhaDaEdicao.EdicaoMaisRecente);
        resultado.Usada.AreaQueDecidiu.Should().BeNull();
    }

    [Fact(DisplayName = "A ordem em que as edições chegam não muda o resultado")]
    public void Escolher_QualquerOrdemDeChegada_DaOMesmoResultado()
    {
        EdicaoDoEnemNaOferta a = ComNota(2024, 700m), b = ComNota(2025, 700m), c = SemResultado(2026);
        EdicaoDoEnemNaOferta[][] ordens = [[a, b, c], [a, c, b], [b, a, c], [b, c, a], [c, a, b], [c, b, a]];

        foreach (EdicaoDoEnemNaOferta[] ordem in ordens)
        {
            ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(Regras(Falta), ordem, null);
            resultado.Comparadas.Select(static comparada => comparada.Edicao).Should().Equal(a, b, c);
            AnoUsado(resultado).Should().Be(2025);
        }
    }

    [Fact(DisplayName = "Zero de quem fez a prova e zero por ausência são causas distintas, e só a edição válida concorre")]
    public void Escolher_ZeroPresenteEAusencia_RegistraCausasDistintas()
    {
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(Regras(Zero, Falta), [
            ComRedacao(2024, 0m, SituacaoDaProvaNoEnem.Presente),
            ComRedacao(2025, 0m, SituacaoDaProvaNoEnem.Ausente),
            ComNota(2026, 500m),
        ], null);

        resultado.Comparadas.Select(static c => c.Eliminacoes.Select(static e => e.Posicao).ToArray())
            .Should().BeEquivalentTo(new int[][] { [0], [1], [] }, static opcoes => opcoes.WithStrictOrdering());
        AnoUsado(resultado).Should().Be(2026);
    }

    [Fact(DisplayName = "Quando todas as edições caem, nenhuma é usada e cada uma guarda todas as suas causas")]
    public void Escolher_TodasEliminadas_DevolveAsCausasDeCadaUma()
    {
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(
            Regras(Corte, Zero, Falta), [SemResultado(2026), ComRedacao(2025, 0m, SituacaoDaProvaNoEnem.Presente), ComRedacao(2024, 0m, SituacaoDaProvaNoEnem.Ausente)], null);

        resultado.Usada.Should().BeNull();
        resultado.Comparadas.SelectMany(static c => c.Eliminacoes.Select(e => (c.Edicao.Edicao.Ano, e.Regra.Codigo))).Should().Equal(
            (2024, Corte.Regra.Codigo), (2024, Falta.Regra.Codigo),
            (2025, Corte.Regra.Codigo), (2025, Zero.Regra.Codigo),
            (2026, Falta.Regra.Codigo));
    }

    [Fact(DisplayName = "Sem resultado no INEP, a regra de falta elimina, e a causa se distingue de quem faltou a um dia de prova")]
    public void Escolher_SemResultado_DistingueDaFaltaEmDiaDeProva()
    {
        EdicaoDoEnemNaOferta faltou = ComRedacao(2024, 0m, SituacaoDaProvaNoEnem.Ausente);

        ResultadoDaEscolhaDaEdicao semNenhum = EscolhaDaEdicaoDoEnem.Escolher(Regras(Falta), [SemResultado(2024), SemResultado(2025)], null);
        ResultadoDaEscolhaDaEdicao faltouEmUma = EscolhaDaEdicaoDoEnem.Escolher(Regras(Falta), [faltou, SemResultado(2025)], null);
        ResultadoDaEscolhaDaEdicao validaEmUma = EscolhaDaEdicaoDoEnem.Escolher(Regras(Falta), [ComNota(2024, 600m), SemResultado(2025)], null);

        semNenhum.Usada.Should().BeNull();
        semNenhum.Comparadas.Should().OnlyContain(static c => c.Eliminacoes.Single().Regra.Codigo == Falta.Regra.Codigo);
        semNenhum.NenhumaEdicaoComResultado.Should().BeTrue();
        faltouEmUma.NenhumaEdicaoComResultado.Should().BeFalse();
        faltouEmUma.Comparadas.Select(static c => c.SemResultadoNoInep).Should().Equal(false, true);
        validaEmUma.NenhumaEdicaoComResultado.Should().BeFalse();
    }

    [Fact(DisplayName = "A ausência na Redação acompanha o corte só de quem faltou a essa prova")]
    public void Escolher_RedacaoAbaixoDoCorte_InformaSeFoiPorAusencia()
    {
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(
            Regras(Corte, Falta), [ComRedacao(2024, 0m, SituacaoDaProvaNoEnem.Ausente), FaltouSoAMatematica(2025, redacao: 380m)], null);

        resultado.Comparadas.Select(static c => c.Eliminacoes.Select(static e => e.Regra.Codigo).ToArray()).Should().AllBeEquivalentTo(
            new[] { Corte.Regra.Codigo, Falta.Regra.Codigo }, static opcoes => opcoes.WithStrictOrdering());
        resultado.Comparadas.Select(static c => c.FaltouARedacao).Should().Equal(true, false);
    }

    [Fact(DisplayName = "Sem resultado e sem regra de falta, a edição não concorre e a pessoa não aparece como eliminada")]
    public void Escolher_SemResultadoSemRegraDeFalta_NaoInventaEliminacao()
    {
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(Regras(Corte), [SemResultado(2025)], null);

        resultado.Usada.Should().BeNull();
        EdicaoDoEnemComparada unica = resultado.Comparadas.Should().ContainSingle().Subject;
        unica.Valida.Should().BeFalse();
        unica.ValorComparado.Should().BeNull();
        unica.Nota.Should().BeNull();
        unica.Eliminacoes.Should().BeEmpty();
    }

    // O valor comparado de quem tem o acréscimo não é verificado: a definição dele ainda não foi confirmada.
    [Fact(DisplayName = "Com o acréscimo, a edição usada entrega a média de que sai a nota final")]
    public void Escolher_ComAcrescimo_EntregaAMediaDaEdicaoUsada()
    {
        ConfiguracaoDoFada acrescimo = AcrescimoDeTeste.Com(1.15m);
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(
            new(Etapa, DuasCasas, [], [AreaDoEnem.Redacao], acrescimo), [ComNota(2024, 600m), ComNota(2025, 800m)], acrescimo);

        AnoUsado(resultado).Should().Be(2025);
        CalculoDaNotaFinal.Calcular(resultado.Usada!.Comparada.Edicao.Media!, DuasCasas, acrescimo).Valor.Should().Be(920.00m);
    }

    [Fact(DisplayName = "Cada edição guarda a nota com e sem o acréscimo, também a eliminada, e a usada tem as mesmas notas da oferta")]
    public void Escolher_ComAcrescimo_GuardaANotaDeCadaEdicao()
    {
        ConfiguracaoDoFada acrescimo = AcrescimoDeTeste.Com(1.15m);
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(
            new(Etapa, DuasCasas, [Corte], [AreaDoEnem.Redacao], acrescimo), [ComNota(2024, 380m), ComNota(2025, 800m), SemResultado(2026)], acrescimo);

        resultado.Comparadas.Select(static c => c.Nota).Should().Equal(new NotaFinalDaOferta(437.00m, 380.00m, true), new NotaFinalDaOferta(920.00m, 800.00m, true), null);
        resultado.Comparadas[0].Valida.Should().BeFalse();
        resultado.Usada!.Comparada.Nota.Should().Be(CalculoDaNotaFinal.Calcular(resultado.Usada.Comparada.Edicao.Media!, DuasCasas, acrescimo));
    }

    [Fact(DisplayName = "A nota mínima da etapa elimina só a edição que não a alcança")]
    public void Escolher_NotaMinimaNaEtapa_EliminaAEdicaoAbaixoDela()
    {
        ResultadoDaEscolhaDaEdicao resultado = EscolhaDaEdicaoDoEnem.Escolher(Regras(NotaMinimaNa(Etapa)), [ComNota(2024, 500m), ComNota(2025, 300m)], null);

        resultado.Comparadas.Select(static c => c.Valida).Should().Equal(true, false);
    }

    [Fact(DisplayName = "Com o Fator, corte, zero, falta e nota mínima de outra etapa têm cálculo")]
    public void Escolher_FatorComNotaMinimaDeOutraEtapa_NaoEliminaPorEla()
    {
        ConfiguracaoDoFada fada = AcrescimoDeTeste.Com(1.15m);
        RegraEliminacao[] regras = [Corte, Zero, Falta, NotaMinimaNa(Guid.CreateVersion7())];

        RegrasDaEscolhaDaEdicao.PossuiPara(fada, regras, Etapa).Should().BeTrue();
        EscolhaDaEdicaoDoEnem.Escolher(new(Etapa, DuasCasas, regras, [AreaDoEnem.Redacao], fada), [ComNota(2025, 450m)], fada)
            .Comparadas.Should().ContainSingle().Which.Valida.Should().BeTrue();
    }

    [Theory(DisplayName = "O acréscimo da pessoa tem de ser o do Fator que o processo declara")]
    [InlineData(true)]
    [InlineData(false)]
    public void Escolher_AcrescimoDiferenteDoDoProcesso_LancaExcecao(bool processoAplica)
    {
        RegrasDaEscolhaDaEdicao regras = new(Etapa, DuasCasas, [], [AreaDoEnem.Redacao], processoAplica ? AcrescimoDeTeste.Com(1.15m) : null);
        Action escolher = () => EscolhaDaEdicaoDoEnem.Escolher(regras, [ComNota(2025, 600m)], AcrescimoDeTeste.Com(1.20m));
        escolher.Should().Throw<ArgumentException>().WithParameterName("acrescimo");
    }

    [Fact]
    public void Escolher_SemEdicoes_LancaExcecao()
    {
        Action escolher = () => EscolhaDaEdicaoDoEnem.Escolher(Regras(), [], null);
        escolher.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Escolher_EdicaoRepetida_LancaExcecao()
    {
        Action escolher = () => EscolhaDaEdicaoDoEnem.Escolher(Regras(), [ComNota(2025, 600m), ComNota(2025, 700m)], null);
        escolher.Should().Throw<ArgumentException>();
    }

    private static RegrasDaEscolhaDaEdicao Regras(params RegraEliminacao[] regras) => new(Etapa, DuasCasas, regras, [AreaDoEnem.Redacao], null);

    private static RegraEliminacao NotaMinimaNa(Guid etapaId) =>
        Regra(RegraDeEliminacaoPorCalculo.NotaMinimaNaEtapa, new ParametrosEliminacaoPorNotaMinimaNaEtapa(etapaId, 500m));

    private static int AnoUsado(ResultadoDaEscolhaDaEdicao resultado) => resultado.Usada!.Comparada.Edicao.Edicao.Ano;

    private static EdicaoDoEnemNaOferta ComNota(int ano, decimal nota) => Edicao(ano, PesosIguais, [nota, nota, nota, nota, nota]);

    private static EdicaoDoEnemNaOferta ComMedia(int ano, decimal soma, decimal pesos) =>
        Criar(ano, new(soma, pesos), ComAMesmaNota(700m));

    private static EdicaoDoEnemNaOferta ComRedacao(int ano, decimal nota, SituacaoDaProvaNoEnem situacao) =>
        Criar(ano, new(5000m, 10m),
            [.. ComAMesmaNota(600m).Where(static area => area.AreaCodigo != AreaDoEnem.Redacao), new(AreaDoEnem.Redacao, nota, situacao)]);

    private static EdicaoDoEnemNaOferta FaltouSoAMatematica(int ano, decimal redacao) =>
        Criar(ano, new(4000m, 10m),
            [.. ComAMesmaNota(600m).Where(static area => area.AreaCodigo is not (AreaDoEnem.Redacao or AreaDoEnem.Matematica)),
             new(AreaDoEnem.Redacao, redacao, SituacaoDaProvaNoEnem.Presente), new(AreaDoEnem.Matematica, 0m, SituacaoDaProvaNoEnem.Ausente)]);

    private static AreaDaAvaliacao[] ComAMesmaNota(decimal nota) =>
        [.. OrdemDasAreas.Select(area => new AreaDaAvaliacao(area, nota, SituacaoDaProvaNoEnem.Presente))];

    private static EdicaoDoEnemNaOferta Edicao(int ano, decimal[] pesos, decimal[] notas) =>
        Criar(ano, new(pesos.Zip(notas, static (peso, nota) => peso * nota).Sum(), pesos.Sum()),
            [.. OrdemDasAreas.Zip(notas, static (area, nota) => new AreaDaAvaliacao(area, nota, SituacaoDaProvaNoEnem.Presente))]);

    private static EdicaoDoEnemNaOferta Criar(int ano, MediaPonderada media, AreaDaAvaliacao[] areas) =>
        new(new EdicaoDoEnemDaNota($"{ano}", ano), EvidenciaDoRetornoDoInep.ComResultado(ano), media, areas);

    private static EdicaoDoEnemNaOferta SemResultado(int ano) =>
        new(new EdicaoDoEnemDaNota($"{ano}", ano), EvidenciaDoRetornoDoInep.SemResultado(ano), null, []);

    private static RegraEliminacao Regra(RegraDeEliminacaoPorCalculo codigo, ParametrosRegraEliminacao parametros) =>
        RegraEliminacao.Criar(ReferenciaRegra.De(codigo.Codigo(), "v1", new string('a', 64)), parametros).Value!;
}
