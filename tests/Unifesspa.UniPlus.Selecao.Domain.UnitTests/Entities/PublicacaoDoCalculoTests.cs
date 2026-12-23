namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PublicacaoDoCalculoTests
{
    private const int Ciclo = 2;

    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Calculo = Guid.CreateVersion7();
    private static readonly IdentidadeDoItemDoEdital Preliminar = Item("PRELIMINAR");

    [Fact(DisplayName = "A publicação original fica ligada ao cálculo do mesmo processo, item e ciclo")]
    public void Registrar_MesmoProcessoItemECiclo_LigaOAtoAoCalculo()
    {
        AtoDoProcesso ato = Original();

        PublicacaoDoCalculo ligacao = PublicacaoDoCalculo.Registrar(ato, Calculo, DoCalculo());

        (ligacao.AtoDoProcessoId, ligacao.ProcessoSeletivoId, ligacao.CalculoId).Should().Be((ato.Id, Processo, Calculo));
        ((IIdentificavel)ligacao).Id.Should().Be(ato.Id, "cada ato publica no máximo um cálculo");
    }

    [Fact(DisplayName = "O cálculo de outro processo é recusado")]
    public void Registrar_OutroProcesso_Recusa() =>
        Registrando(Original(), DoCalculo(processo: Guid.CreateVersion7())).Should().Throw<ArgumentException>().WithParameterName("itemDoCalculo");

    [Fact(DisplayName = "O cálculo feito para outro item do edital é recusado")]
    public void Registrar_OutroItem_Recusa() =>
        Registrando(Original(), DoCalculo(item: Item("DEFINITIVO"))).Should().Throw<ArgumentException>().WithParameterName("itemDoCalculo");

    [Theory(DisplayName = "O cálculo do ciclo anterior ou do seguinte é recusado")]
    [InlineData(Ciclo - 1)]
    [InlineData(Ciclo + 1)]
    public void Registrar_OutroCiclo_Recusa(int ciclo) =>
        Registrando(Original(), DoCalculo(ciclo: ciclo)).Should().Throw<ArgumentException>().WithParameterName("itemDoCalculo");

    [Fact(DisplayName = "O ato que não publica item do edital não publica cálculo")]
    public void Registrar_AtoSemItem_Recusa() =>
        Registrando(Ato(publicacao: null), DoCalculo()).Should().Throw<ArgumentException>().WithParameterName("itemDoCalculo");

    [Fact(DisplayName = "A publicação feita dentro de uma chamada não publica o cálculo do processo inteiro")]
    public void Registrar_PublicacaoDaChamada_Recusa()
    {
        ContextoDaPublicacao chamada = new(Guid.CreateVersion7(), Guid.CreateVersion7());
        AtoDoProcesso ato = Ato(PublicacaoDoItemDoEdital.Original(Preliminar, Ciclo, Guid.CreateVersion7(), chamada));

        Registrando(ato, DoCalculo()).Should().Throw<ArgumentException>().WithParameterName("itemDoCalculo");
    }

    [Fact(DisplayName = "A correção não escolhe o próprio cálculo")]
    public void Registrar_Correcao_Recusa() =>
        Registrando(Correcao(Guid.CreateVersion7()), DoCalculo()).Should().Throw<ArgumentException>().WithMessage("*repete o do ato corrigido*");

    [Fact(DisplayName = "O cálculo sem identificador é recusado")]
    public void Registrar_CalculoVazio_Recusa() =>
        FluentActions.Invoking(() => PublicacaoDoCalculo.Registrar(Original(), Guid.Empty, DoCalculo()))
            .Should().Throw<ArgumentOutOfRangeException>().WithParameterName("calculoId");

    [Fact(DisplayName = "A correção, e a correção da correção, repetem o cálculo da publicação original")]
    public void Repetir_CorrecoesSeguidas_MantemOCalculo()
    {
        AtoDoProcesso original = Original();
        AtoDoProcesso primeira = Correcao(original.Id);
        AtoDoProcesso segunda = Correcao(primeira.Id);

        PublicacaoDoCalculo daPrimeira = PublicacaoDoCalculo.Repetir(primeira, PublicacaoDoCalculo.Registrar(original, Calculo, DoCalculo()));
        PublicacaoDoCalculo daSegunda = PublicacaoDoCalculo.Repetir(segunda, daPrimeira);

        (daPrimeira.AtoDoProcessoId, daPrimeira.ProcessoSeletivoId, daPrimeira.CalculoId).Should().Be((primeira.Id, Processo, Calculo));
        (daSegunda.AtoDoProcessoId, daSegunda.ProcessoSeletivoId, daSegunda.CalculoId).Should().Be((segunda.Id, Processo, Calculo));
    }

    [Fact(DisplayName = "A correção de outro ato não repete o cálculo")]
    public void Repetir_CorrecaoDeOutroAto_Recusa() =>
        Repetindo(Correcao(Guid.CreateVersion7()), DaOriginal(Original())).Should().Throw<ArgumentException>().WithMessage("*ato que ela corrige*");

    [Fact(DisplayName = "O ato que não corrige nenhum não repete cálculo")]
    public void Repetir_PublicacaoOriginal_Recusa() =>
        Repetindo(Original(), DaOriginal(Original())).Should().Throw<ArgumentException>().WithMessage("*ato que ela corrige*");

    [Fact(DisplayName = "A correção de outro processo não repete o cálculo")]
    public void Repetir_OutroProcesso_Recusa()
    {
        AtoDoProcesso original = Original();

        Repetindo(Correcao(original.Id, processo: Guid.CreateVersion7()), DaOriginal(original))
            .Should().Throw<ArgumentException>().WithMessage("*outro processo*");
    }

    private static Action Registrando(AtoDoProcesso ato, OcorrenciaDoItemDoEdital item) => () => PublicacaoDoCalculo.Registrar(ato, Calculo, item);

    private static Action Repetindo(AtoDoProcesso correcao, PublicacaoDoCalculo doAtoCorrigido) => () => PublicacaoDoCalculo.Repetir(correcao, doAtoCorrigido);

    private static PublicacaoDoCalculo DaOriginal(AtoDoProcesso original) => PublicacaoDoCalculo.Registrar(original, Calculo, DoCalculo());

    private static OcorrenciaDoItemDoEdital DoCalculo(Guid? processo = null, IdentidadeDoItemDoEdital? item = null, int ciclo = Ciclo) =>
        OcorrenciaDoItemDoEdital.Criar(processo ?? Processo, (item ?? Preliminar).Chave, ciclo);

    private static IdentidadeDoItemDoEdital Item(string papel) =>
        IdentidadeDoItemDoEdital.DaChaveGravada($"fase:0193d7c0-0000-7000-8000-000000000001|RESULTADO_FINAL|{papel}");

    private static AtoDoProcesso Original() => Ato(PublicacaoDoItemDoEdital.Original(Preliminar, Ciclo, Guid.CreateVersion7()));

    private static AtoDoProcesso Correcao(Guid atoCorrigido, Guid? processo = null) =>
        Ato(PublicacaoDoItemDoEdital.Correcao(Preliminar), atoCorrigido, processo);

    private static AtoDoProcesso Ato(PublicacaoDoItemDoEdital? publicacao, Guid? atoCorrigido = null, Guid? processo = null) => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(
            Guid.CreateVersion7(), processo ?? Processo, "RESULTADO_FINAL", "Resultado final", "1/2027", new DateOnly(2027, 1, 26), "Diretor do CEPS",
            "ceps", "processo", Guid.CreateVersion7(), [], PublicacaoDoItem: publicacao, AtoCorrigidoId: atoCorrigido,
            MotivoDaCorrecao: atoCorrigido is null ? null : "Erro de digitação"),
        new DateTimeOffset(2027, 1, 26, 12, 0, 0, TimeSpan.Zero)).Value!;
}
