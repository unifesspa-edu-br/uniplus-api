namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static OfertasDeTeste;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>
/// O curso com 40 vagas e 150 candidatos fictícios da simulação de Física, com a ordem de ocupação decidida pelo CEPS em 21/12/2026. Cada
/// candidato é só a posição na ordem de classificação, a nota final e as modalidades em que concorre.
/// </summary>
public sealed class CenariosDeFisicaTests
{
    private static readonly string[] CotasDaLei = ["LB_PPI", "LB_Q", "LB_PCD", "LB_EP", "LI_PPI", "LI_Q", "LI_PCD", "LI_EP"];

    private static readonly Dictionary<char, string> ModalidadesDoGrupo = new()
    {
        ['A'] = "AC AC_PCD LI_EP LI_PCD",
        ['B'] = "AC LB_EP LB_PPI LI_EP LI_PPI",
        ['C'] = "AC LI_EP LI_PPI",
        ['D'] = "AC",
        ['E'] = "AC LB_EP LI_EP",
        ['F'] = "AC LB_EP LB_Q LI_EP LI_Q",
        ['G'] = "AC AC_PCD LB_EP LB_PCD LI_EP LI_PCD",
        ['H'] = "AC LI_EP LI_Q",
        ['I'] = "AC AC_PCD",
        ['J'] = "AC LI_EP",
    };

    /// <summary>O grupo de modalidades de cada candidato, do primeiro ao último da classificação.</summary>
    private const string Classificacao =
        "ABBCBDEADDCCECCFBBECBDCECDDGCBEHGCIIDBDJJBDBJDAFJH"
        + "CCADBACBDHFJDBFIGDBHFEJJBDHCBGDDACGBJEDJADFADDDCBD"
        + "DCHAJDDEEDJJEDEICDEDHDEDJCDBDFJIHBBDDEDJCEECBFJBJE";

    /// <summary>A nota final de cada candidato, na mesma sequência de <see cref="Classificacao"/>.</summary>
    private static readonly decimal[] NotasFinais =
    [
        813.05m, 765.71m, 761.36m, 750.43m, 743.02m, 736.87m, 731.36m, 728.68m, 721.50m, 716.18m, 711.79m, 706.87m, 705.19m, 677.98m, 676.92m,
        676.12m, 669.53m, 669.01m, 668.54m, 666.32m, 665.56m, 658.20m, 656.84m, 656.45m, 652.61m, 645.97m, 641.12m, 638.43m, 638.41m, 635.47m,
        633.78m, 632.08m, 630.87m, 628.46m, 628.25m, 628.19m, 623.74m, 623.24m, 622.45m, 621.33m, 616.38m, 616.25m, 612.23m, 610.03m, 609.29m,
        609.22m, 607.51m, 605.11m, 603.22m, 602.33m, 601.96m, 599.77m, 597.93m, 596.68m, 593.21m, 592.57m, 591.68m, 591.46m, 590.74m, 589.73m,
        587.99m, 586.10m, 585.36m, 584.31m, 584.07m, 583.33m, 582.50m, 581.87m, 577.94m, 574.92m, 574.04m, 573.85m, 573.25m, 573.09m, 572.86m,
        571.90m, 569.90m, 569.26m, 568.69m, 565.80m, 564.72m, 562.82m, 558.40m, 558.13m, 557.96m, 555.61m, 554.25m, 551.89m, 550.03m, 548.00m,
        547.20m, 545.08m, 542.62m, 540.81m, 539.03m, 538.51m, 537.69m, 533.07m, 531.63m, 531.16m, 530.15m, 529.18m, 526.91m, 526.55m, 526.06m,
        525.07m, 524.23m, 521.53m, 521.41m, 519.00m, 517.68m, 517.08m, 516.84m, 515.62m, 510.75m, 510.19m, 508.90m, 508.30m, 506.46m, 506.44m,
        506.35m, 503.76m, 502.29m, 496.59m, 496.45m, 494.44m, 493.50m, 493.42m, 492.43m, 491.38m, 490.74m, 489.49m, 483.04m, 482.25m, 474.93m,
        473.98m, 469.00m, 465.95m, 464.91m, 463.69m, 461.00m, 455.53m, 455.41m, 455.37m, 455.19m, 454.94m, 454.05m, 445.13m, 424.81m, 403.27m,
    ];

    [Fact(DisplayName = "Das notas à ocupação: a menor nota de cada modalidade é a da simulação")]
    public void OrdenarEOcupar_NotasDaSimulacao_DaAMenorNotaDeCadaModalidade()
    {
        CandidatoNaOferta[] candidatos = [.. NotasFinais.Select(static (nota, indice) => Pessoa(NumeroInventado(indice), nota)).OrderBy(static pessoa => pessoa.NumeroInscricao)];
        Dictionary<Guid, IReadOnlySet<string>> modalidades = Classificacao.Select(static (grupo, indice) => (grupo, indice)).ToDictionary(
            static item => Identidade(NumeroInventado(item.indice)), static item => (IReadOnlySet<string>)ModalidadesDoGrupo[item.grupo].Split(' ').ToHashSet());

        OrdemCalculada ordem = (OrdemCalculada)OrdenacaoDosCandidatos.Ordenar(candidatos, [PorAreas(), PorIdade()]);
        OcupacaoConcluida resultado = (OcupacaoConcluida)OcupacaoDaOferta.Ocupar(Quadro(), Oferta, ordem, modalidades);

        Dictionary<Guid, decimal> notas = candidatos.ToDictionary(static pessoa => pessoa.InscricaoId, static pessoa => pessoa.NotaFinal);
        resultado.Preenchidas.GroupBy(static vaga => vaga.ModalidadeDaVaga).Select(vagas => (vagas.Key, vagas.Min(vaga => notas[vaga.InscricaoId]))).Should().Equal(
            ("AC", 676.92m), ("LI_EP", 676.12m), ("LI_PCD", 638.43m), ("LI_PPI", 628.46m), ("LB_EP", 668.54m),
            ("LB_PCD", 630.87m), ("LB_Q", 605.11m), ("LB_PPI", 568.69m), ("AC_PCD", 628.19m));
    }

    [Fact(DisplayName = "UNI-REQ-0266 e 0268: com as inscrições como estão, as 40 vagas são ocupadas sem remanejamento, e a AC_PCD é a última")]
    public void Ocupar_InscricoesComoEstao_OcupaAs40VagasSemRemanejar()
    {
        OcupacaoConcluida resultado = Ocupar();

        resultado.Preenchidas.Should().HaveCount(40).And.OnlyContain(static vaga => vaga.ModalidadeDaVaga == vaga.ModalidadeUtilizada);
        UltimaPessoaDeCadaModalidade(resultado).Should().Equal(
            ("AC", 15), ("LI_EP", 16), ("LI_PCD", 28), ("LI_PPI", 34), ("LB_EP", 19), ("LB_PCD", 33), ("LB_Q", 48), ("LB_PPI", 79), ("AC_PCD", 36));
        Remanejadas(resultado).Should().BeEmpty();
    }

    [Fact(DisplayName = "UNI-REQ-0056: sem candidato na LB_Q, a vaga dela vai à LB_PPI, o primeiro destino da linha")]
    public void Ocupar_SemCandidatoNaLbQ_RemanejaALbPpi() =>
        Remanejadas(Ocupar("LB_Q")).Should().Equal((38, "LB_Q", "LB_PPI"));

    [Fact(DisplayName = "UNI-REQ-0056: sem candidato na LB_PPI, as 9 vagas vão à LB_Q até esgotar e depois à LB_PCD")]
    public void Ocupar_SemCandidatoNaLbPpi_RemanejaALbQEDepoisALbPcd() => Remanejadas(Ocupar("LB_PPI")).Should().Equal(
        (61, "LB_PPI", "LB_Q"), (65, "LB_PPI", "LB_Q"), (71, "LB_PPI", "LB_Q"), (93, "LB_PPI", "LB_Q"), (130, "LB_PPI", "LB_Q"), (146, "LB_PPI", "LB_Q"),
        (67, "LB_PPI", "LB_PCD"), (80, "LB_PPI", "LB_PCD"), (85, "LB_PPI", "LB_PCD"));

    [Fact(DisplayName = "UNI-REQ-0056 e 0268: sem pessoa com deficiência, as vagas LI_PCD e LB_PCD vão à LB_PPI e as da AC_PCD vão à AC")]
    public void Ocupar_SemPessoaComDeficiencia_RemanejaAsVagas() => Remanejadas(Ocupar("LI_PCD", "LB_PCD", "AC_PCD")).Should().Equal(
        (17, "LI_PCD", "LB_PPI"), (42, "LB_PCD", "LB_PPI"), (22, "AC_PCD", "AC"), (24, "AC_PCD", "AC"));

    // Números de 1 a 150, sem relação com a classificação: 37 não tem divisor comum com 150, e por isso nenhum se repete.
    private static int NumeroInventado(int indice) => 1 + (indice * 37 % 150);

    private static OcupacaoConcluida Ocupar(params string[] modalidadesSemCandidato) => (OcupacaoConcluida)OfertasDeTeste.Ocupar(
        Quadro(), [.. Classificacao.Select(grupo => string.Join(' ', ModalidadesDoGrupo[grupo].Split(' ').Except(modalidadesSemCandidato)))]);

    private static VagasDeclaradas Quadro() => Vagas(new("AC", 15), Cota("LI_EP", 1), Cota("LI_PCD", 1), Cota("LI_Q", 0), Cota("LI_PPI", 9),
        Cota("LB_EP", 1), Cota("LB_PCD", 1), Cota("LB_Q", 1), Cota("LB_PPI", 9), new("AC_PCD", 2, "AC"));

    private static Linha Cota(string codigo, int vagas) => new(codigo, vagas, [.. CotasDaLei.Where(outra => outra != codigo), "AC"]);

    private static IEnumerable<(int, string, string)> Remanejadas(OcupacaoConcluida resultado) =>
        Preenchidas(resultado.Preenchidas).Where(static vaga => vaga.DaVaga != vaga.Utilizada);

    private static IEnumerable<(string, int)> UltimaPessoaDeCadaModalidade(OcupacaoConcluida resultado) =>
        Preenchidas(resultado.Preenchidas).GroupBy(static vaga => vaga.DaVaga).Select(static vagas => (vagas.Key, vagas.Max(static vaga => vaga.Pessoa)));
}
