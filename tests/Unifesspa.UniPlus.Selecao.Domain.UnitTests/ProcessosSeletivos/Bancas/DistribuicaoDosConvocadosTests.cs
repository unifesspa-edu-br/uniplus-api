namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class DistribuicaoDosConvocadosTests
{
    private static readonly Guid A = Guid.CreateVersion7();
    private static readonly Guid B = Guid.CreateVersion7();
    private static readonly Guid C = Guid.CreateVersion7();
    private static readonly Guid D = Guid.CreateVersion7();

    [Fact(DisplayName = "Bancas iguais alternam pela posição e, no empate, pela ordem de entrada")]
    public void BancasIguais_AlternamPelaPosicaoEPelaOrdemDeEntrada()
    {
        LugarQueRecebeConvocados lugar = Lugar([Banca(A, "AC"), Banca(B, "AC")]);

        Distribuir([lugar], Convocado(2, "AC"), Convocado(1, "AC"), Convocado(1, "AC"), Convocado(2, "AC"))
            .Should().BeEquivalentTo(new[] { new[] { A }, [A], [B], [B] }, static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "A mesma lista tem sempre a mesma resposta")]
    public void MesmaLista_MesmaResposta()
    {
        LugarQueRecebeConvocados lugar = Lugar([Banca(A, "AC"), Banca(B, "AC"), Banca(C, "AC")]);
        ConvocadoADistribuir[] convocados = [.. Enumerable.Range(0, 20).Select(static i => Convocado((i % 5) + 1, "AC"))];

        Distribuir([lugar], convocados).Should().BeEquivalentTo(Distribuir([lugar], convocados), static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "Quem não passa pelo lugar não conta na alternância das bancas dele")]
    public void QuemNaoPassa_NaoContaNaAlternancia()
    {
        LugarQueRecebeConvocados lugar = Lugar([Banca(A, "AC"), Banca(B, "AC")]);

        Distribuir([lugar], Convocado(1, "AC"), Convocado(2, "AC", Ternario.Falso), Convocado(3, "AC"))
            .Should().BeEquivalentTo(new[] { new[] { A }, [], [B] }, static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "A alternância conta em separado por lugar, por grupo e por modalidades que as bancas atendem")]
    public void Alternancia_ContaEmSeparado()
    {
        LugarQueRecebeConvocados primeiro = Lugar([Banca(A, "AC"), Banca(B, "AC"), Banca(C, "LI_Q", "LB_Q"), Banca(D, "LI_Q", "LB_Q")]);
        LugarQueRecebeConvocados segundo = Lugar([Banca(A, "LI_Q", "LB_Q", "AC"), Banca(B, "LI_Q", "LB_Q", "AC")], [Banca(C, "LI_Q", "LB_Q", "AC")]);

        Distribuir([primeiro, segundo], Convocado(1, "AC", Ternario.Verdadeiro, Ternario.Falso),
                Convocado(2, "LI_Q", Ternario.Verdadeiro, Ternario.Verdadeiro), Convocado(3, "LB_Q", Ternario.Verdadeiro, Ternario.Verdadeiro))
            .Should().BeEquivalentTo(new[] { new[] { A }, [C, A, C], [D, B, C] }, static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "Sem banca que atenda a modalidade em um dos grupos, o convocado fica sem banca")]
    public void ModalidadeSemBancaEmUmGrupo_SemBanca() =>
        Distribuir([Lugar([Banca(A, "AC")], [Banca(B, "LI_Q")])], Convocado(1, "AC")).Should().Equal([null]);

    [Fact(DisplayName = "A banca que não declara as modalidades não atende ninguém")]
    public void BancaSemListaDeModalidades_SemBanca() =>
        Distribuir([Lugar([new BancaQueRecebeConvocados(A, FiltroDeModalidades.Ausente)])], Convocado(1, "AC")).Should().Equal([null]);

    [Fact(DisplayName = "Sem saber se o convocado passa por um lugar, ele fica sem banca, mesmo com banca nos demais")]
    public void LugarIndeterminado_SemBanca() =>
        Distribuir([Lugar([Banca(A, "AC")]), Lugar([Banca(B, "AC")])], Convocado(1, "AC", Ternario.Verdadeiro, Ternario.Indeterminado)).Should().Equal([null]);

    [Fact(DisplayName = "Quem não passa por lugar nenhum não vai a banca alguma, e isso não é falta de banca")]
    public void NenhumLugar_SemBancasESemRecusa() =>
        Distribuir([Lugar([Banca(A, "AC")])], Convocado(1, "LI_Q", Ternario.Falso)).Single().Should().NotBeNull().And.BeEmpty();

    private static IReadOnlyList<IReadOnlyList<Guid>?> Distribuir(LugarQueRecebeConvocados[] lugares, params ConvocadoADistribuir[] convocados) =>
        DistribuicaoDosConvocados.Distribuir(lugares, convocados);

    private static ConvocadoADistribuir Convocado(int posicao, string modalidade, params Ternario[] passa) =>
        new(posicao, modalidade, passa.Length == 0 ? [Ternario.Verdadeiro] : passa);

    private static LugarQueRecebeConvocados Lugar(params IReadOnlyList<BancaQueRecebeConvocados>[] grupos) => new(null, grupos);

    private static BancaQueRecebeConvocados Banca(Guid id, params string[] modalidades) => new(id, new FiltroDeModalidades(true, modalidades));
}
