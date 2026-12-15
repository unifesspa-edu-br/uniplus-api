namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AceiteDaPessoaParaAssinarTests
{
    private const string OutraConta = "conta-0002";

    [Fact]
    public void ConfirmarAceite_PrimeiraVez_VinculaAContaERegistraOsInstantes()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();

        Result resultado = pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, PessoaDeTeste.Conta, 1, PessoaDeTeste.Instante);

        resultado.IsSuccess.Should().BeTrue();
        pessoa.Aceite.RevisaoConfirmada.Should().Be(1);
        pessoa.Aceite.PrimeiroAceiteEm.Should().Be(PessoaDeTeste.Instante);
        pessoa.Aceite.UltimoAceiteEm.Should().Be(PessoaDeTeste.Instante);
        pessoa.Aceite.VinculadoA(PessoaDeTeste.Emissor, PessoaDeTeste.Conta).Should().BeTrue();
        pessoa.AceiteVigente.Should().BeTrue();
        pessoa.PodeSerEscolhida.Should().BeTrue();
        pessoa.VersaoDoCadastro.Should().Be(2);
    }

    [Fact]
    public void ConfirmarAceite_RepetidoComAMesmaContaEMesmaRevisao_RecusaPorFaltaDePendenciaESemMudar()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        AceiteDoPapelDeAssinante antes = pessoa.Aceite;

        Result resultado = pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, PessoaDeTeste.Conta, 1, PessoaDeTeste.Instante.AddHours(1));

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(CadastroDeAssinantesErrorCodes.AceiteSemPendencia);
        pessoa.Aceite.Should().Be(antes);
        pessoa.VersaoDoCadastro.Should().Be(2);
    }

    [Fact]
    public void ConfirmarAceite_NovaRevisaoDepoisDaTransferencia_ConservaOPrimeiroAceiteEMudaOUltimo()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        pessoa.Transferir(PessoaDeTeste.UnidadeB);
        DateTimeOffset depois = PessoaDeTeste.Instante.AddDays(2);

        pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, PessoaDeTeste.Conta, 2, depois).IsSuccess.Should().BeTrue();

        pessoa.Aceite.PrimeiroAceiteEm.Should().Be(PessoaDeTeste.Instante);
        pessoa.Aceite.UltimoAceiteEm.Should().Be(depois);
        pessoa.AceiteVigente.Should().BeTrue();
    }

    [Fact]
    public void ConfirmarAceite_ContaDiferenteDaVinculada_RecusaESemMudar()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        pessoa.Transferir(PessoaDeTeste.UnidadeB);

        Result resultado = pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, OutraConta, 2, PessoaDeTeste.Instante);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(CadastroDeAssinantesErrorCodes.ContaDiferenteDaVinculada);
        pessoa.Aceite.RevisaoConfirmada.Should().Be(1);
        pessoa.Aceite.VinculadoA(PessoaDeTeste.Emissor, PessoaDeTeste.Conta).Should().BeTrue();
    }

    [Fact]
    public void ConfirmarAceite_MesmoCodigoEmOutroEmissor_Recusa()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        pessoa.Reativar();

        pessoa.ConfirmarAceite("https://outro.exemplo.test/realms/x", PessoaDeTeste.Conta, 2, PessoaDeTeste.Instante)
            .Error!.Code.Should().Be(CadastroDeAssinantesErrorCodes.ContaDiferenteDaVinculada);
    }

    [Fact]
    public void ConfirmarAceite_PessoaInativa_Recusa()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();
        pessoa.Desativar();

        pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, PessoaDeTeste.Conta, 1, PessoaDeTeste.Instante)
            .Error!.Code.Should().Be(CadastroDeAssinantesErrorCodes.AceiteDePessoaInativa);
    }

    [Fact]
    public void ConfirmarAceite_RevisaoAntigaDepoisDeMudanca_RecusaPorRevisaoDivergente()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();
        pessoa.Transferir(PessoaDeTeste.UnidadeB);

        pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, PessoaDeTeste.Conta, 1, PessoaDeTeste.Instante)
            .Error!.Code.Should().Be(CadastroDeAssinantesErrorCodes.RevisaoDoAceiteDivergente);
        pessoa.Aceite.RevisaoConfirmada.Should().Be(0);
    }

    [Fact]
    public void ConfirmarAceite_ContaEmBranco_Recusa()
    {
        PessoaDeTeste.Nova().ConfirmarAceite(" ", PessoaDeTeste.Conta, 1, PessoaDeTeste.Instante)
            .Error!.Code.Should().Be(CadastroDeAssinantesErrorCodes.ContaDoAceiteInvalida);
    }

    [Fact]
    public void ConfirmarAceite_InativaComOutraContaESemPendencia_SomaTodasAsRecusasNaOrdem()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        pessoa.Desativar();

        Result resultado = pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, OutraConta, 1, PessoaDeTeste.Instante);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            CadastroDeAssinantesErrorCodes.AceiteDePessoaInativa,
            CadastroDeAssinantesErrorCodes.ContaDiferenteDaVinculada,
            CadastroDeAssinantesErrorCodes.AceiteSemPendencia);
    }

    [Fact]
    public void ConfirmarAceite_AposDesativarEReativar_ExigeNovaConfirmacao()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        pessoa.Desativar();
        pessoa.Reativar();

        pessoa.AceiteVigente.Should().BeFalse();
        pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, PessoaDeTeste.Conta, 2, PessoaDeTeste.Instante).IsSuccess.Should().BeTrue();
        pessoa.AceiteVigente.Should().BeTrue();
    }

    [Fact]
    public void Recusas_NaoCarregamNomeCpfEmailTelefoneNemConta()
    {
        List<Result> recusas = RecusasDeTodasAsOperacoes();

        string texto = string.Join(" ", recusas.SelectMany(r => r.Errors).Select(e => $"{e.Error.Code} {e.Error.Message}"));

        recusas.Should().OnlyContain(r => r.IsFailure);
        texto.Should().NotContain(PessoaDeTeste.NomeDaPessoa).And.NotContain(PessoaDeTeste.CpfDaPessoa)
            .And.NotContain("exemplo.test").And.NotContain("99999")
            .And.NotContain(PessoaDeTeste.Conta).And.NotContain(OutraConta).And.NotContain(PessoaDeTeste.Emissor);
    }

    [Fact]
    public void PodeSerEscolhida_SoComPessoaAtivaEAceiteVigente()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();
        pessoa.PodeSerEscolhida.Should().BeFalse();

        pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, PessoaDeTeste.Conta, 1, PessoaDeTeste.Instante);
        pessoa.PodeSerEscolhida.Should().BeTrue();

        pessoa.Desativar();
        pessoa.PodeSerEscolhida.Should().BeFalse();
    }

    private static List<Result> RecusasDeTodasAsOperacoes()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.ComAceiteConfirmado();
        pessoa.Desativar();
        return
        [
            pessoa.ConfirmarAceite(PessoaDeTeste.Emissor, OutraConta, 1, PessoaDeTeste.Instante),
            pessoa.ConfirmarAceite(" ", " ", 1, PessoaDeTeste.Instante),
            pessoa.Desativar(),
            pessoa.Remover(),
            PessoaDeTeste.Nova().Reativar(),
            PessoaDeTeste.Nova().Transferir(PessoaDeTeste.UnidadeA),
            PessoaDeTeste.Nova().AlterarNomeOuContatos(" ", null, null),
        ];
    }
}
