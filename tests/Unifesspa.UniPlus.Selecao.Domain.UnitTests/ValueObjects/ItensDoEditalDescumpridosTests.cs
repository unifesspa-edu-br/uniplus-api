namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ItensDoEditalDescumpridosTests
{
    private const string Campo = "itensDoEdital";
    private static readonly string ComVinteCaracteres = new('9', 20);
    private static readonly string ComVinteEUmCaracteres = new('9', 21);

    [Fact(DisplayName = "Os itens são opcionais: a lista nula e a vazia são aceitas")]
    public void Criar_SemItens_Aceita()
    {
        Criar(null).Value!.Itens.Should().BeEmpty();
        Criar().Value!.Itens.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os itens ficam na ordem em que foram informados, sem os espaços e as quebras de linha das pontas")]
    public void Criar_VariosItens_PreservaAOrdem() =>
        Criar("9.2.1", " 3.8\r\n", "3.8.", "a").Value!.Itens.Should().Equal("9.2.1", "3.8", "3.8.", "a");

    [Fact(DisplayName = "O item com 20 caracteres é aceito, mesmo com espaços nas pontas")]
    public void Criar_VinteCaracteres_Aceita() =>
        Criar($" {ComVinteCaracteres} ").Value!.Itens.Should().Equal(ComVinteCaracteres);

    [Fact(DisplayName = "O comprimento é medido e o item é gravado na forma composta dos caracteres")]
    public void Criar_AcentoDecomposto_MedeEGravaNaFormaComposta()
    {
        string composto = new('á', 20);

        Criar(composto.Normalize(NormalizationForm.FormD)).Value!.Itens.Should().Equal(composto);
    }

    [Fact(DisplayName = "Não há limite de quantidade de itens")]
    public void Criar_MilItens_AceitaNaOrdem()
    {
        string[] itens = [.. Enumerable.Range(1, 1_000).Select(static numero => $"9.{numero}")];

        ItensDoEditalDescumpridos.Criar(itens, Campo).Value!.Itens.Should().Equal(itens);
    }

    [Fact(DisplayName = "O item vazio, o só de espaços e o nulo são recusados como não informados, uma vez cada")]
    public void Criar_ItemVazio_RecusaComoNaoInformado() =>
        Resumo(Criar("", "  ", null, "")).Should().Equal(
            (0, CodigosDeValidacao.Obrigatorio), (1, CodigosDeValidacao.Obrigatorio),
            (2, CodigosDeValidacao.Obrigatorio), (3, CodigosDeValidacao.Obrigatorio));

    [Fact(DisplayName = "O item com 21 caracteres é recusado pelo tamanho")]
    public void Criar_VinteEUmCaracteres_Recusa() =>
        Resumo(Criar(ComVinteEUmCaracteres)).Should().Equal((0, CodigosDeValidacao.Tamanho));

    [Fact(DisplayName = "Quebra de linha, tabulação, caractere invisível ou de controle e Unicode inválido são recusados pelo formato")]
    public void Criar_CaractereNaoAceito_RecusaPeloFormato()
    {
        string[] itens = ["3\n8", "3\r8", "3\t8", "3\08", "3\u00078", "3\u202E8", "3\u20288", "3.8\u000B", "3\uD8008", "3\uFFFE8"];

        foreach (string item in itens)
            Resumo(Criar(item)).Should().Equal((0, CodigosDeValidacao.Formato));
    }

    [Fact(DisplayName = "O item repetido é recusado da segunda vez em diante, sem diferenciar acento nem maiúscula")]
    public void Criar_Repetido_RecusaDaSegundaOcorrenciaEmDiante() =>
        Resumo(Criar("9.39.1 a)", "9.39.1 A)", " 9.39.1 á) ", "inciso é", "INCISO E".Normalize(NormalizationForm.FormD)))
            .Should().Equal(
                (1, ParecerDaBancaErrorCodes.ItemDoEditalRepetido), (2, ParecerDaBancaErrorCodes.ItemDoEditalRepetido),
                (4, ParecerDaBancaErrorCodes.ItemDoEditalRepetido));

    [Fact(DisplayName = "Pontuação diferente faz itens diferentes")]
    public void Criar_PontuacaoDiferente_NaoEhRepeticao() => Criar("3.8", "3.8.", "38").IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "Todos os defeitos saem juntos, e um não esconde o outro no mesmo item")]
    public void Criar_VariosDefeitos_SequenciaCompleta() =>
        Resumo(Criar("3.8", "", "9\t2", " 3.8", ComVinteEUmCaracteres, ComVinteEUmCaracteres, "9\t2", $"{ComVinteEUmCaracteres}\n1"))
            .Should().Equal(
                (1, CodigosDeValidacao.Obrigatorio),
                (2, CodigosDeValidacao.Formato),
                (3, ParecerDaBancaErrorCodes.ItemDoEditalRepetido),
                (4, CodigosDeValidacao.Tamanho),
                (5, CodigosDeValidacao.Tamanho),
                (5, ParecerDaBancaErrorCodes.ItemDoEditalRepetido),
                (6, CodigosDeValidacao.Formato),
                (6, ParecerDaBancaErrorCodes.ItemDoEditalRepetido),
                (7, CodigosDeValidacao.Tamanho),
                (7, CodigosDeValidacao.Formato));

    [Fact(DisplayName = "A recusa aponta o campo informado, cita a posição e não repete o que foi digitado")]
    public void Criar_Recusa_CitaAPosicaoENaoOValor()
    {
        IReadOnlyList<FieldError> recusas = ItensDoEditalDescumpridos.Criar(
            ["", "segredo digitado na linha", "xyz\twq", "kv 7", "KV 7"], "itens[2].itensDoEdital").Errors;

        recusas.Select(static recusa => recusa.Field).Should().Equal(
            "itens[2].itensDoEdital[0]", "itens[2].itensDoEdital[1]", "itens[2].itensDoEdital[2]", "itens[2].itensDoEdital[4]");
        recusas.Select(static recusa => recusa.Error.Message.Split("posição ")[1][..1]).Should().Equal("1", "2", "3", "5");
        recusas.Select(static recusa => recusa.Error.Message).Should().NotContain(static mensagem =>
            mensagem.Contains("segredo", StringComparison.Ordinal) || mensagem.Contains("xyz", StringComparison.Ordinal)
            || mensagem.Contains("kv", StringComparison.OrdinalIgnoreCase));
    }

    [Fact(DisplayName = "A lista de itens não se altera depois de criada, nem pela lista que a originou")]
    public void Itens_DepoisDeCriados_NaoSeAlteram()
    {
        string?[] informados = ["3.8"];
        ItensDoEditalDescumpridos itens = ItensDoEditalDescumpridos.Criar(informados, Campo).Value!;

        informados[0] = "9.9";

        itens.Itens.Should().Equal("3.8");
        FluentActions.Invoking(() => ((IList<string>)itens.Itens)[0] = "9.9").Should().Throw<NotSupportedException>();
    }

    private static Result<ItensDoEditalDescumpridos> Criar(params string?[]? itens) => ItensDoEditalDescumpridos.Criar(itens, Campo);

    private static IEnumerable<(int Posicao, string Codigo)> Resumo(Result<ItensDoEditalDescumpridos> resultado) =>
        resultado.Errors.Select(static recusa =>
            (int.Parse(recusa.Field![(Campo.Length + 1)..^1], System.Globalization.CultureInfo.InvariantCulture), recusa.Error.Code));
}
