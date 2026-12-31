namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class ContatoDaPessoaNoProcessoTests
{
    [Fact]
    public void Alterar_ContatoInformado_PreservaEmailInstitucional()
    {
        ContatoDaPessoaNoProcesso contato = Criar();
        contato.GravarEmailInstitucional(Email.Criar("institucional@exemplo.test").Value!);
        contato.Alterar(ContatoInformado.Criar("(94) 98888-0000", "novo@exemplo.test").Value!);
        contato.EmailInstitucional!.Valor.Should().Be("institucional@exemplo.test");
        contato.Email.Valor.Should().Be("novo@exemplo.test");
    }

    [Fact]
    public void GravarEmailInstitucional_OutroEndereco_PreservaContatoInformado()
    {
        ContatoDaPessoaNoProcesso contato = Criar();
        contato.GravarEmailInstitucional(Email.Criar("novo@exemplo.test").Value!);
        contato.Email.Valor.Should().Be("contato@exemplo.test");
        contato.EmailInstitucional!.Valor.Should().Be("novo@exemplo.test");
    }

    private static ContatoDaPessoaNoProcesso Criar() => ContatoDaPessoaNoProcesso.Criar(
        Guid.NewGuid(), new("emissor", "conta"), ContatoInformado.Criar("(94) 99999-0000", "contato@exemplo.test").Value!);
}
