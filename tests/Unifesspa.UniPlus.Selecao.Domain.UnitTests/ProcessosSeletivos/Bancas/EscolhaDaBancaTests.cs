namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class EscolhaDaBancaTests
{
    private static readonly Guid A = Guid.CreateVersion7();
    private static readonly Guid B = Guid.CreateVersion7();
    private static readonly Guid C = Guid.CreateVersion7();

    [Fact(DisplayName = "Bancas prontas desde o início dividem as pessoas por igual, na ordem do edital")]
    public void Escolher_TodasProntas_DividePorIgual() =>
        Distribuir(5, new(), Prontas(A, B, C)).Should().Equal(A, B, C, A, B);

    [Fact(DisplayName = "Vai à banca que recebeu menos pessoas, qualquer que seja a posição dela no edital")]
    public void Escolher_UmaComMenos_VaiAEla() =>
        EscolhaDaBanca.Escolher([A, B, C], Prontas(A, B, C), new Dictionary<Guid, int> { [A] = 3, [B] = 2, [C] = 1 }).Should().Be(C);

    [Fact(DisplayName = "No empate, vai à primeira na ordem do edital")]
    public void Escolher_Empate_SegueAOrdemDoEdital() =>
        EscolhaDaBanca.Escolher([B, A, C], Prontas(A, B, C), new Dictionary<Guid, int> { [A] = 1, [B] = 1, [C] = 2 }).Should().Be(B);

    [Fact(DisplayName = "A banca com menos pessoas que não está pronta é pulada")]
    public void Escolher_MenorNaoPronta_VaiAProntaComMenos() =>
        EscolhaDaBanca.Escolher([A, B, C], Prontas(A, C), new Dictionary<Guid, int> { [A] = 2, [C] = 1 }).Should().Be(C);

    [Fact(DisplayName = "A que fica pronta depois recebe as próximas pessoas até igualar as outras")]
    public void Escolher_BancaProntaDepois_RecebeAteIgualar()
    {
        Dictionary<Guid, int> recebidas = new();
        Distribuir(2, recebidas, Prontas(A)).Should().Equal(A, A);

        Distribuir(4, recebidas, Prontas(A, B)).Should().Equal(B, B, A, B);
    }

    [Fact(DisplayName = "Sem banca pronta, ou sem banca que atenda, ninguém é escolhido")]
    public void Escolher_SemBancaPronta_NaoEscolhe()
    {
        EscolhaDaBanca.Escolher([A, B], Prontas(), new Dictionary<Guid, int>()).Should().BeNull();
        EscolhaDaBanca.Escolher([], Prontas(A), new Dictionary<Guid, int>()).Should().BeNull();
    }

    private static List<Guid> Distribuir(int pessoas, Dictionary<Guid, int> recebidas, HashSet<Guid> prontas)
    {
        List<Guid> escolhidas = [];
        for (int pessoa = 0; pessoa < pessoas; pessoa++)
        {
            Guid banca = EscolhaDaBanca.Escolher([A, B, C], prontas, recebidas)!.Value;
            recebidas[banca] = recebidas.GetValueOrDefault(banca) + 1;
            escolhidas.Add(banca);
        }

        return escolhidas;
    }

    private static HashSet<Guid> Prontas(params Guid[] bancas) => [.. bancas];
}
