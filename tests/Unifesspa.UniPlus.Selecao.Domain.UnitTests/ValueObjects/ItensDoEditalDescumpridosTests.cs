namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ItensDoEditalDescumpridosTests
{
    private static readonly string ComVinteCaracteres = new('9', 20);
    private static readonly string ComVinteEUmCaracteres = new('9', 21);

    [Fact(DisplayName = "Os itens são opcionais: a lista nula e a vazia são aceitas")]
    public void Criar_SemItens_Aceita()
    {
        ItensDoEditalDescumpridos.Criar(null).Value!.Itens.Should().BeEmpty();
        ItensDoEditalDescumpridos.Criar([]).Value!.Itens.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os itens ficam na ordem em que foram informados, sem os espaços das pontas")]
    public void Criar_VariosItens_PreservaAOrdem() =>
        ItensDoEditalDescumpridos.Criar(["9.2.1", " 3.8 ", "3.8.", "a"]).Value!.Itens.Should().Equal("9.2.1", "3.8", "3.8.", "a");

    [Fact(DisplayName = "O item com 20 caracteres é aceito, mesmo com espaços nas pontas")]
    public void Criar_VinteCaracteres_Aceita() =>
        ItensDoEditalDescumpridos.Criar([$" {ComVinteCaracteres} "]).Value!.Itens.Should().Equal(ComVinteCaracteres);

    [Fact(DisplayName = "Não há limite de quantidade de itens")]
    public void Criar_MuitosItens_Aceita() =>
        ItensDoEditalDescumpridos.Criar([.. Enumerable.Range(1, 500).Select(static numero => $"9.{numero}")]).Value!.Itens.Should().HaveCount(500);

    [Fact(DisplayName = "O item com 21 caracteres, o vazio, o nulo e o que tem caractere nulo são recusados")]
    public void Criar_ItemInvalido_Recusa()
    {
        foreach (string? item in new[] { ComVinteEUmCaracteres, "", "  ", null, "3\08" })
            ItensDoEditalDescumpridos.Criar([item]).Errors.Should().Equal(RecusaDaPosicao(0));
    }

    [Fact(DisplayName = "Cada item inválido ou repetido dá uma recusa na posição dele, e o primeiro dos repetidos não é recusado")]
    public void Criar_VariosDefeitos_AcumulaPorPosicao() =>
        ItensDoEditalDescumpridos.Criar(["3.8", "", "9.2", " 3.8", ComVinteEUmCaracteres, "3.8"]).Errors
            .Should().Equal(RecusaDaPosicao(1), RecusaDaPosicao(3), RecusaDaPosicao(4), RecusaDaPosicao(5));

    [Fact(DisplayName = "A lista de itens não se altera depois de criada, nem pela lista que a originou")]
    public void Itens_DepoisDeCriados_NaoSeAlteram()
    {
        string?[] informados = ["3.8"];
        ItensDoEditalDescumpridos itens = ItensDoEditalDescumpridos.Criar(informados).Value!;

        informados[0] = "9.9";

        itens.Itens.Should().Equal("3.8");
        FluentActions.Invoking(() => ((IList<string>)itens.Itens)[0] = "9.9").Should().Throw<NotSupportedException>();
    }

    private static FieldError RecusaDaPosicao(int posicao) => new($"itensDescumpridos[{posicao}]",
        new DomainError(ParecerDaClassificacaoErrorCodes.ItensDescumpridosInvalidos, "Cada item tem de 1 a 20 caracteres e não se repete."));
}
