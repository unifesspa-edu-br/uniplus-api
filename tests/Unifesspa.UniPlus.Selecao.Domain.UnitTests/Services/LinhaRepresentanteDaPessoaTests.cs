namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class LinhaRepresentanteDaPessoaTests
{
    private static LinhaDoConflito Linha(int numero, params NotaDoConflito[] notas) =>
        new(Guid.NewGuid(), numero, "", notas, []);

    [Fact]
    public void Escolher_ListaVazia_LancaArgumentException()
    {
        Action escolher = () => LinhaRepresentanteDaPessoa.Escolher([]);

        escolher.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("linhasEmpatadas");
    }

    [Fact]
    public void Escolher_ListaNula_LancaArgumentNullException()
    {
        Action escolher = () => LinhaRepresentanteDaPessoa.Escolher(null!);

        escolher.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Escolher_NotaMaiorNaPrimeiraArea_VenceOutraAreaMaior()
    {
        LinhaDoConflito primeira = Linha(1, new NotaDoConflito("REDACAO", 200, SituacaoDaProvaNoEnem.Presente), new NotaDoConflito("MATEMATICA", 10, SituacaoDaProvaNoEnem.Presente));
        LinhaDoConflito segunda = Linha(2, new NotaDoConflito("REDACAO", 100, SituacaoDaProvaNoEnem.Presente), new NotaDoConflito("MATEMATICA", 900, SituacaoDaProvaNoEnem.Presente));
        LinhaRepresentanteDaPessoa.Escolher([segunda, primeira]).Should().Be(primeira);
        LinhaRepresentanteDaPessoa.Escolher([segunda with { NumeroDaLinha = 1 }, primeira with { NumeroDaLinha = 2 }]).Notas.Should().Equal(primeira.Notas);
    }

    [Fact]
    public void Escolher_NotasIguais_PresencaVenceAusencia()
    {
        LinhaDoConflito presente = Linha(1, new NotaDoConflito("REDACAO", 100, SituacaoDaProvaNoEnem.Presente));
        LinhaDoConflito ausente = Linha(2, new NotaDoConflito("REDACAO", 100, SituacaoDaProvaNoEnem.Ausente));
        LinhaRepresentanteDaPessoa.Escolher([ausente, presente]).Should().Be(presente);
    }

    [Fact]
    public void Escolher_LinhasIguais_EscolhePrimeiraComMesmaAvaliacao()
    {
        LinhaDoConflito primeira = Linha(1, new NotaDoConflito("REDACAO", 100, SituacaoDaProvaNoEnem.Presente));
        LinhaDoConflito segunda = primeira with { NumeroDaLinha = 2 };
        LinhaRepresentanteDaPessoa.Escolher([primeira, segunda]).Should().Be(primeira);
        LinhaRepresentanteDaPessoa.Escolher([segunda, primeira]).Should().Be(segunda);
        LinhaRepresentanteDaPessoa.Escolher([segunda, primeira]).Notas.Should().Equal(primeira.Notas);
    }

    [Fact]
    public void Escolher_AreaAusente_NotaPresenteVence()
    {
        LinhaDoConflito presente = Linha(1, new NotaDoConflito("REDACAO", 0, SituacaoDaProvaNoEnem.Presente));
        LinhaDoConflito ausente = Linha(2);
        LinhaRepresentanteDaPessoa.Escolher([ausente, presente]).Should().Be(presente);
    }
}
