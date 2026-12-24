namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CandidatosDeTeste;

public sealed class OrdenacaoDosCandidatosTests
{
    private static readonly CriterioQueDesempatou PelaIdade = new(2, "DESEMPATE_MAIOR_IDADE", "v1", null);

    [Fact(DisplayName = "A nota final maior vem primeiro, sem olhar os critérios de desempate")]
    public void Ordenar_NotasDiferentes_SegueANotaFinal() =>
        Numeros(OrdenacaoDosCandidatos.Ordenar([Pessoa(1, 500.10m), Pessoa(2, 700m), Pessoa(3, 500.11m)], [PorAreas(), PorIdade()])).Should().Equal(2, 3, 1);

    [Fact(DisplayName = "Quem a nota separa não tem critério de desempate, nem quando há empate resolvido no grupo de baixo")]
    public void Ordenar_SeparadasPelaNota_FicamSemCriterio() =>
        Desempates(Ordenar(Pessoa(1, 700), Pessoa(2, 600).ComAreas(810, 1, 1, 1, 1), Pessoa(3, 600).ComAreas(800, 1, 1, 1, 1), Pessoa(4, 500)))
            .Should().Equal(null, null, PelaArea(AreaDoEnem.Redacao), null);

    [Fact(DisplayName = "Quem fica atrás pela segunda área tem o critério com essa área")]
    public void Ordenar_SeparadasPelaSegundaArea_GuardaEssaArea() =>
        Desempates(Ordenar(Pessoa(1).ComAreas(800, 601, 1, 1, 1), Pessoa(2).ComAreas(800, 600, 900, 900, 900)))
            .Should().Equal(null, PelaArea(AreaDoEnem.Linguagens));

    [Fact(DisplayName = "Quem lidera um grupo que o critério seguinte divide mantém o critério que o separou do grupo de cima")]
    public void Ordenar_GrupoDivididoDepois_PrimeiraMantemOCriterioAnterior() =>
        Desempates(Ordenar(Pessoa(1).ComAreas(900, 1, 1, 1, 1), Iguais(2).NascidaEm(1999, 1, 1), Iguais(3).NascidaEm(2000, 1, 1)))
            .Should().Equal(null, PelaArea(AreaDoEnem.Redacao), PelaIdade);

    [Fact(DisplayName = "A posição em texto não diz qual critério desempatou")]
    public void EmTexto_PosicaoComCriterio_NaoMostraOCriterio() =>
        new PosicaoNaOrdem(2, Identidade(1), null, PelaIdade).ToString().Should().NotContain("IDADE");

    [Fact(DisplayName = "Com a mesma nota final, vem primeiro a maior Redação")]
    public void Ordenar_MesmaNota_DesempataPelaRedacao() =>
        Numeros(Ordenar(Pessoa(1).ComAreas(800, 900, 900, 900, 900), Pessoa(2).ComAreas(820, 1, 1, 1, 1))).Should().Equal(2, 1);

    [Fact(DisplayName = "Com a mesma Redação, vem primeiro a maior nota na área seguinte da lista")]
    public void Ordenar_MesmaRedacao_DesempataPelaAreaSeguinte() =>
        Numeros(Ordenar(Pessoa(1).ComAreas(800, 600, 900, 900, 900), Pessoa(2).ComAreas(800, 601, 1, 1, 1))).Should().Equal(2, 1);

    [Fact(DisplayName = "Com as mesmas notas nas cinco áreas, vem primeiro quem nasceu antes")]
    public void Ordenar_MesmasAreas_DesempataPelaIdade() =>
        Numeros(Ordenar(Iguais(1).NascidaEm(2000, 3, 11), Iguais(2).NascidaEm(2000, 3, 10))).Should().Equal(2, 1);

    [Fact(DisplayName = "Pessoas iguais em todos os critérios ficam marcadas com o mesmo empate, e só a primeira tem o critério que as separou de cima")]
    public void Ordenar_IguaisEmTudo_MarcaOEmpateSemCriterio()
    {
        OrdemDaOferta ordem = Ordenar(
            Iguais(4).NascidaEm(2001, 1, 1), Iguais(3).NascidaEm(2000, 1, 1), Iguais(2).NascidaEm(2000, 1, 1), Iguais(1).NascidaEm(1999, 1, 1));

        ((OrdemCalculada)ordem).Posicoes.Should().Equal(
            new PosicaoNaOrdem(1, Identidade(1), null, null),
            new PosicaoNaOrdem(2, Identidade(2), 1, PelaIdade),
            new PosicaoNaOrdem(3, Identidade(3), 1, null),
            new PosicaoNaOrdem(4, Identidade(4), null, PelaIdade));
    }

    [Fact(DisplayName = "Dois empates sem critério têm números diferentes")]
    public void Ordenar_DoisEmpates_NumeraCadaUm() =>
        ((OrdemCalculada)OrdenacaoDosCandidatos.Ordenar([Pessoa(1, 9), Pessoa(2, 9), Pessoa(3, 8), Pessoa(4, 8)], []))
            .Posicoes.Select(static posicao => posicao.EmpateSemCriterio).Should().Equal(1, 1, 2, 2);

    [Fact(DisplayName = "A ordem é a mesma em mil execuções com a entrada embaralhada")]
    public void Ordenar_MilExecucoesEmbaralhadas_DevolveAMesmaOrdem()
    {
        CandidatoNaOferta[] pessoas = [.. Enumerable.Range(1, 60)
            .Select(numero => Pessoa(numero, 600 + (numero % 7)).ComAreas(numero % 5, numero % 3, 1, 1, 1).NascidaEm(2000, 1 + (numero % 2), 1))];
        IReadOnlyList<int> esperada = Numeros(Ordenar(pessoas));
        Random sorteio = new(20270115);
        for (int execucao = 0; execucao < 1000; execucao++)
        {
            sorteio.Shuffle(pessoas);
            Numeros(Ordenar(pessoas)).Should().Equal(esperada);
        }
    }

    [Fact(DisplayName = "Oferta sem pessoa candidata tem ordem vazia")]
    public void Ordenar_SemPessoas_DevolveOrdemVazia() => Numeros(Ordenar()).Should().BeEmpty();

    [Fact(DisplayName = "Inscrição ou número de inscrição repetido é defeito de quem chama")]
    public void Ordenar_InscricaoRepetida_Lanca()
    {
        FluentActions.Invoking(() => Ordenar(Pessoa(1), Pessoa(1) with { NumeroInscricao = "00000009" })).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => Ordenar(Pessoa(1), Pessoa(2) with { NumeroInscricao = "00000001" })).Should().Throw<ArgumentException>();
    }

    private static CriterioQueDesempatou PelaArea(string area) => new(1, "DESEMPATE_MAIOR_NOTA_AREA_ENEM", "v1", area);

    private static IEnumerable<CriterioQueDesempatou?> Desempates(OrdemDaOferta ordem) =>
        ((OrdemCalculada)ordem).Posicoes.Select(static posicao => posicao.Desempate);

    private static CandidatoNaOferta Iguais(int numero) => Pessoa(numero).ComAreas(800, 700, 600, 500, 400);

    private static OrdemDaOferta Ordenar(params CandidatoNaOferta[] pessoas) => OrdenacaoDosCandidatos.Ordenar(pessoas, [PorAreas(), PorIdade()]);
}
