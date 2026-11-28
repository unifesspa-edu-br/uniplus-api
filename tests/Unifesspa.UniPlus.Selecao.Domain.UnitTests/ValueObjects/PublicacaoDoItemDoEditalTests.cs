namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PublicacaoDoItemDoEditalTests
{
    private static IdentidadeDoItemDoEdital Item()
    {
        FaseCronograma fase = FaseDeTeste.Criar(1, "FASE");

        return IdentidadeDoItemDoEdital.DaFase(fase, ProdutoDaFase.Criar("RESULTADO_PRELIMINAR", PapelDaPublicacaoPrevista.Preliminar));
    }

    [Fact(DisplayName = "A publicação original do ciclo 1 não substitui nenhuma outra")]
    public void Original_PrimeiroCiclo_SemSubstituida()
    {
        PublicacaoDoItemDoEdital publicacao = PublicacaoDoItemDoEdital.Original(Item(), 1);

        publicacao.Ciclo.Should().Be(1);
        publicacao.PublicacaoSubstituidaId.Should().BeNull();
    }

    [Fact(DisplayName = "A publicação original do ciclo 2 guarda a publicação do ciclo anterior que substitui")]
    public void Original_CicloSeguinte_GuardaASubstituida()
    {
        Guid anterior = Guid.CreateVersion7();

        PublicacaoDoItemDoEdital publicacao = PublicacaoDoItemDoEdital.Original(Item(), 2, anterior);

        publicacao.Ciclo.Should().Be(2);
        publicacao.PublicacaoSubstituidaId.Should().Be(anterior);
    }

    [Fact(DisplayName = "O ciclo seguinte ao primeiro sem a publicação substituída é recusado")]
    public void Original_CicloSeguinteSemSubstituida_Lanca()
    {
        Func<PublicacaoDoItemDoEdital> criar = () => PublicacaoDoItemDoEdital.Original(Item(), 2);

        criar.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "O ciclo seguinte ao primeiro com identificador vazio de publicação substituída é recusado")]
    public void Original_CicloSeguinteComSubstituidaVazia_Lanca()
    {
        Func<PublicacaoDoItemDoEdital> criar = () => PublicacaoDoItemDoEdital.Original(Item(), 2, Guid.Empty);

        criar.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "O primeiro ciclo com publicação substituída é recusado")]
    public void Original_PrimeiroCicloComSubstituida_Lanca()
    {
        Func<PublicacaoDoItemDoEdital> criar = () => PublicacaoDoItemDoEdital.Original(Item(), 1, Guid.CreateVersion7());

        criar.Should().Throw<ArgumentException>();
    }

    [Theory(DisplayName = "Ciclo zero ou negativo é recusado")]
    [InlineData(0)]
    [InlineData(-1)]
    public void Original_CicloMenorQueUm_Lanca(int ciclo)
    {
        Func<PublicacaoDoItemDoEdital> criar = () => PublicacaoDoItemDoEdital.Original(Item(), ciclo);

        criar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact(DisplayName = "A correção leva só o item, sem ciclo e sem publicação substituída")]
    public void Correcao_SemCicloENemSubstituida()
    {
        IdentidadeDoItemDoEdital item = Item();

        PublicacaoDoItemDoEdital publicacao = PublicacaoDoItemDoEdital.Correcao(item);

        publicacao.Item.Should().Be(item);
        publicacao.Ciclo.Should().BeNull();
        publicacao.PublicacaoSubstituidaId.Should().BeNull();
    }
}
