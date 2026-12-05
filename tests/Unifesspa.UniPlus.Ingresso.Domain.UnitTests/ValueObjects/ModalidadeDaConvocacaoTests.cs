namespace Unifesspa.UniPlus.Ingresso.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;

public sealed class ModalidadeDaConvocacaoTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Criar_CodigoVazio_Recusa(string codigo) => ConferirCodigo(codigo);

    [Fact]
    public void Criar_CodigoAcimaDoLimite_Recusa() => ConferirCodigo(new string('A', 61));

    [Fact]
    public void Criar_CodigoNulo_Recusa() => ConferirCodigo(null!);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Criar_NomeVazio_Recusa(string nome) => ConferirNome(nome);

    [Fact]
    public void Criar_NomeAcimaDoLimite_Recusa() => ConferirNome(new string('A', 201));

    [Fact]
    public void Criar_NomeNulo_Recusa() => ConferirNome(null!);

    [Fact]
    public void Criar_TextosNoLimite_Aceita()
    {
        ModalidadeDaConvocacao modalidade = new(new string('A', 60), new string('B', 200));
        modalidade.Codigo.Should().HaveLength(60);
        modalidade.Nome.Should().HaveLength(200);
    }

    private static void ConferirCodigo(string codigo)
    {
        Action criar = () => _ = new ModalidadeDaConvocacao(codigo, "Nome");
        criar.Should().Throw<ArgumentException>().Which.Message.Should().StartWith("O código da modalidade é obrigatório e deve ter até 60 caracteres.");
    }

    private static void ConferirNome(string nome)
    {
        Action criar = () => _ = new ModalidadeDaConvocacao("CODIGO", nome);
        criar.Should().Throw<ArgumentException>().Which.Message.Should().StartWith("O nome da modalidade é obrigatório e deve ter até 200 caracteres.");
    }
}
