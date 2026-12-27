namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class DesignacaoQueRespondeTests
{
    private readonly BancaDeTeste _banca = new();

    [Fact]
    public void DesignacaoQueRespondePor_TitularEmExercicio_RetornaATitular()
    {
        DesignacaoNaBanca titular = _banca.Titular("titular");
        _banca.LugaresNoDia(10).DesignacaoQueRespondePor(titular.Id).Should().BeSameAs(titular);
    }

    [Fact]
    public void DesignacaoQueRespondePor_SubstituicoesEmCurso_RetornaQuemSubstituiPorUltimo()
    {
        DesignacaoNaBanca presidencia = _banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = _banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        DesignacaoNaBanca suplente = _banca.Suplente("suplente");
        _banca.Substituir(presidencia, vice, 1, 20);
        _banca.Substituir(vice, suplente, 1, 20);

        _banca.LugaresNoDia(10).DesignacaoQueRespondePor(presidencia.Id).Should().BeSameAs(suplente);
    }

    [Fact]
    public void DesignacaoQueRespondePor_SubstituicaoEncerrada_RetornaATitular()
    {
        DesignacaoNaBanca titular = _banca.Titular("titular");
        DesignacaoNaBanca suplente = _banca.Suplente("suplente");
        _banca.Substituir(titular, suplente, 1, 5);

        _banca.LugaresNoDia(10).DesignacaoQueRespondePor(suplente.Id).Should().BeSameAs(titular);
    }

    [Fact]
    public void DesignacaoQueRespondePor_TitularSubstituidaDeNovo_RetornaASubstitutaAtual()
    {
        DesignacaoNaBanca titular = _banca.Titular("titular");
        DesignacaoNaBanca anterior = _banca.Suplente("anterior");
        DesignacaoNaBanca atual = _banca.Suplente("atual");
        _banca.Substituir(titular, anterior, 1, 5);
        _banca.Substituir(titular, atual, 6, 20);

        _banca.LugaresNoDia(10).DesignacaoQueRespondePor(anterior.Id).Should().BeSameAs(atual);
    }

    [Fact]
    public void DesignacaoQueRespondePor_VariasSubstituicoesEncerradas_UsaAMaisRecente()
    {
        DesignacaoNaBanca primeira = _banca.Titular("primeira");
        DesignacaoNaBanca ultima = _banca.Titular("ultima");
        DesignacaoNaBanca suplente = _banca.Suplente("suplente");
        _banca.Substituir(ultima, suplente, 5, 8);
        _banca.Substituir(primeira, suplente, 1, 4);

        _banca.LugaresNoDia(10).DesignacaoQueRespondePor(suplente.Id).Should().BeSameAs(ultima);
    }

    [Fact]
    public void DesignacaoQueRespondePor_QuemSaiuSemSubstituto_RetornaNulo()
    {
        DesignacaoNaBanca titular = _banca.Titular("titular", ate: 5);
        _banca.LugaresNoDia(10).DesignacaoQueRespondePor(titular.Id).Should().BeNull();
    }

    [Fact]
    public void DesignacaoQueRespondePor_SubstituicaoFutura_NaoConsideraEncerrada()
    {
        DesignacaoNaBanca titular = _banca.Titular("titular");
        DesignacaoNaBanca suplente = _banca.Suplente("suplente");
        _banca.Substituir(titular, suplente, 15, 20);

        _banca.LugaresNoDia(10).DesignacaoQueRespondePor(suplente.Id).Should().BeNull();
    }

    [Fact]
    public void DesignacaoQueRespondePor_SubstituicoesQueRetornamAQuemJaFoiConsultado_RetornaNulo()
    {
        DesignacaoNaBanca titular = _banca.Titular("titular");
        DesignacaoNaBanca suplente = _banca.Suplente("suplente");
        _banca.Substituir(titular, suplente, 1, 20);
        _banca.Substituir(suplente, titular, 1, 20);

        _banca.LugaresNoDia(10).DesignacaoQueRespondePor(suplente.Id).Should().BeNull();
    }
}
