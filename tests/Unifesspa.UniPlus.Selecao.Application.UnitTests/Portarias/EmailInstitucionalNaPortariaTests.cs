namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class EmailInstitucionalNaPortariaTests
{
    [Fact]
    public async Task Incluir_ContaInstitucional_GravaOsDoisEnderecosSeparados()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.ContaCom("institucional@instituicao.test");
        await c.IncluirAsync(termo: c.ComTermoAberto());
        await c.Contatos.Received(1).GravarAsync(Arg.Is<ContatoDaPessoaNoProcesso>(contato =>
            contato.Email.Valor == "maria@exemplo.test" && contato.EmailInstitucional!.Valor == "institucional@instituicao.test"), default);
    }

    [Fact]
    public void ToString_PessoaProcurada_NaoMostraEmailInstitucional()
    {
        PessoaProcurada pessoa = new(true, null, null, Email.Criar("institucional@instituicao.test").Value!, []);
        pessoa.ToString().Should().Be(nameof(PessoaProcurada));
    }
}
