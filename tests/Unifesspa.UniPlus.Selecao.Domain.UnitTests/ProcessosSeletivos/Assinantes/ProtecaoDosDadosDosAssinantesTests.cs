namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

public sealed class ProtecaoDosDadosDosAssinantesTests
{
    [Fact]
    public void ToString_PessoaDoCadastro_NaoExibeCodigoNemNome()
    {
        PessoaDoCadastroDeAssinantes pessoa = new("conta-ficticia-a", "Pessoa fictícia", Guid.Empty, true, true);
        pessoa.ToString().Should().NotContain(pessoa.Codigo).And.NotContain(pessoa.Nome);
    }

    [Fact]
    public void ToString_CadastroDosAssinantes_NaoExibePessoas()
    {
        PessoaDoCadastroDeAssinantes pessoa = new("conta-ficticia-a", "Pessoa fictícia", Guid.Empty, true, true);
        CadastroDosAssinantes cadastro = CadastroDosAssinantes.Lido(
            new Dictionary<string, PessoaDoCadastroDeAssinantes> { [pessoa.Codigo] = pessoa }, new([]), new HashSet<Guid>());
        cadastro.ToString().Should().Be("CadastroDosAssinantes");
    }

    [Fact]
    public void ToString_AssinanteDaEmissao_NaoExibeCodigoNemNome()
    {
        AssinanteDaEmissao pessoa = new(1, "conta-ficticia-a", "Pessoa fictícia");
        pessoa.ToString().Should().NotContain(pessoa.Codigo).And.NotContain(pessoa.Nome);
    }

    [Fact]
    public void ToString_FaseNaoAdotada_NaoExibeCodigos()
    {
        AssinantesDeFaseNaoAdotada fase = new(0, "fase", new[] { "conta-ficticia-a" });
        fase.ToString().Should().NotContain("conta-ficticia-a");
    }
}
