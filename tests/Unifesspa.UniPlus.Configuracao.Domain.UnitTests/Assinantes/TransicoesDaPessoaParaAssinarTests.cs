namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class TransicoesDaPessoaParaAssinarTests
{
    [Fact]
    public void Transferir_ParaOutraUnidade_SomaRevisaoEConservaAceiteEConta()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        AceiteDoPapelDeAssinante antes = pessoa.Aceite;

        Result resultado = pessoa.Transferir(PessoaDeTeste.UnidadeB);

        resultado.IsSuccess.Should().BeTrue();
        pessoa.UnidadeId.Should().Be(PessoaDeTeste.UnidadeB);
        pessoa.Aceite.RevisaoAtual.Should().Be(antes.RevisaoAtual + 1);
        pessoa.Aceite.RevisaoConfirmada.Should().Be(antes.RevisaoConfirmada);
        pessoa.Aceite.UltimoAceiteEm.Should().Be(antes.UltimoAceiteEm);
        pessoa.Aceite.PrimeiroAceiteEm.Should().Be(antes.PrimeiroAceiteEm);
        pessoa.Aceite.VinculadoA(PessoaDeTeste.Emissor, PessoaDeTeste.Conta).Should().BeTrue();
        pessoa.AceitePendente.Should().BeTrue();
        pessoa.AceiteVigente.Should().BeFalse();
    }

    [Fact]
    public void Transferir_ParaAMesmaUnidade_RecusaESemMudar()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();

        Result resultado = pessoa.Transferir(PessoaDeTeste.UnidadeA);

        resultado.Errors.Single().Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.UnidadeDeDestinoIgualAtual);
        pessoa.Aceite.RevisaoAtual.Should().Be(1);
        pessoa.VersaoDoCadastro.Should().Be(1);
    }

    [Fact]
    public void Transferir_ParaUnidadeVazia_Recusa()
    {
        PessoaDeTeste.Nova().Transferir(Guid.Empty).Errors.Single().Error.Code
            .Should().Be(CadastroDeAssinantesErrorCodes.UnidadeObrigatoria);
    }

    [Fact]
    public void Transferir_DeAParaBDeVoltaAA_ARevisaoNuncaVolta()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        int revisaoConfirmada = pessoa.Aceite.RevisaoConfirmada;

        pessoa.Transferir(PessoaDeTeste.UnidadeB);
        pessoa.Transferir(PessoaDeTeste.UnidadeA);

        pessoa.UnidadeId.Should().Be(PessoaDeTeste.UnidadeA);
        pessoa.Aceite.RevisaoAtual.Should().Be(revisaoConfirmada + 2);
        pessoa.AceitePendente.Should().BeTrue();
        pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, PessoaDeTeste.Conta, revisaoConfirmada, PessoaDeTeste.Instante)
            .Error!.Code.Should().Be(CadastroDeAssinantesErrorCodes.RevisaoDoAceiteDivergente);
    }

    [Fact]
    public void Desativar_PessoaAtiva_ConservaOAceiteENaoMudaARevisao()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        AceiteDoPapelDeAssinante antes = pessoa.Aceite;

        pessoa.Desativar().IsSuccess.Should().BeTrue();

        pessoa.Situacao.Should().Be(SituacaoDoCadastroDeAssinante.Inativa);
        pessoa.Aceite.Should().Be(antes);
        pessoa.AceiteVigente.Should().BeFalse();
        pessoa.PodeSerEscolhida.Should().BeFalse();
    }

    [Fact]
    public void Desativar_PessoaJaInativa_Recusa()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();
        pessoa.Desativar();

        pessoa.Desativar().Error!.Code.Should().Be(CadastroDeAssinantesErrorCodes.PessoaJaInativa);
    }

    [Fact]
    public void Reativar_PessoaInativa_SomaRevisaoEExigeNovoAceite()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        pessoa.Desativar();

        pessoa.Reativar().IsSuccess.Should().BeTrue();

        pessoa.Ativa.Should().BeTrue();
        pessoa.Aceite.RevisaoAtual.Should().Be(2);
        pessoa.AceitePendente.Should().BeTrue();
        pessoa.Aceite.JaAceitou.Should().BeTrue();
    }

    [Fact]
    public void Reativar_PessoaAtiva_RecusaESemSomarRevisao()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();

        pessoa.Reativar().Error!.Code.Should().Be(CadastroDeAssinantesErrorCodes.PessoaJaAtiva);
        pessoa.Aceite.RevisaoAtual.Should().Be(1);
    }

    [Fact]
    public void Remover_PessoaQueNuncaAceitou_Permite()
    {
        PessoaDeTeste.Nova().Remover().IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Remover_PessoaQueJaAceitouMesmoDesativada_Recusa()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        pessoa.Desativar();

        pessoa.Remover().Error!.Code.Should().Be(CadastroDeAssinantesErrorCodes.RemocaoDeQuemJaAceitou);
    }

    [Fact]
    public void CadaMudanca_SomaUmAVersaoDoCadastro()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();

        pessoa.Transferir(PessoaDeTeste.UnidadeB);
        pessoa.Desativar();
        pessoa.Reativar();

        pessoa.VersaoDoCadastro.Should().Be(4);
    }

    [Fact]
    public void AlterarNomeOuContatos_Pendente_ConservaOAceiteEMudaOsDados()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        AceiteDoPapelDeAssinante antes = pessoa.Aceite;
        Email novoEmail = Email.Criar("outro.endereco@exemplo.test").ValorEsperado();

        Result resultado = pessoa.AlterarNomeOuContatos("  Outro Nome ", novoEmail, null);

        resultado.IsSuccess.Should().BeTrue();
        pessoa.Nome.Should().Be("Outro Nome");
        pessoa.Email.Should().Be(novoEmail);
        pessoa.Telefone.Valor.Should().Be("94999990000");
        pessoa.Aceite.Should().Be(antes);
        pessoa.VersaoDoCadastro.Should().Be(3);
    }

    [Fact]
    public void AlterarNomeOuContatos_NadaInformado_ConservaTudoESemSomarVersao()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();

        pessoa.AlterarNomeOuContatos(null, null, null).IsSuccess.Should().BeTrue();

        pessoa.Nome.Should().Be(PessoaDeTeste.NomeDaPessoa);
        pessoa.VersaoDoCadastro.Should().Be(1);
    }

    [Theory]
    [InlineData("", CadastroDeAssinantesErrorCodes.NomeObrigatorio)]
    [InlineData("   ", CadastroDeAssinantesErrorCodes.NomeObrigatorio)]
    public void AlterarNomeOuContatos_NomeVazio_RecusaESemMudar(string nome, string codigo)
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();

        pessoa.AlterarNomeOuContatos(nome, null, null).Error!.Code.Should().Be(codigo);
        pessoa.Nome.Should().Be(PessoaDeTeste.NomeDaPessoa);
    }

    [Fact]
    public void AlterarNomeOuContatos_NomeComMaisDeDuzentosCaracteres_Recusa()
    {
        PessoaDeTeste.Nova().AlterarNomeOuContatos(new string('a', 201), null, null).Error!.Code
            .Should().Be(CadastroDeAssinantesErrorCodes.NomeTamanho);
    }
}
