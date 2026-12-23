namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O lugar continua o mesmo quando outra designação sucede a encerrada: a de mesma função ou, na falta dela, vice e integrante
/// entre si.
/// </summary>
public sealed class SucessaoNosLugaresDaBancaTests
{
    private readonly BancaDeTeste _banca = new();

    private Guid? LugarNoDia(DesignacaoNaBanca designacao, int dia) => _banca.LugaresNoDia(dia).DaPessoa(designacao.Pessoa)?.LugarId;

    [Theory]
    [InlineData("ana")]
    [InlineData("bruno")]
    public void DesignacaoRevogadaERefeita_ComAMesmaOuOutraPessoa_ConservaOLugar(string contaDaNova)
    {
        DesignacaoNaBanca primeira = _banca.Titular("ana");
        Guid? antes = LugarNoDia(primeira, 1);
        _banca.Revogar(primeira, 2);
        DesignacaoNaBanca nova = _banca.Titular(contaDaNova, designadaNoDia: 3);

        antes.Should().Be(primeira.Id);
        _banca.LugaresNoDia(4).DaPessoa(nova.Pessoa).Should().BeEquivalentTo(
            new { LugarId = primeira.Id, DesignacaoDeQuemVotaId = nova.Id, FuncaoDoVoto = FuncaoNaBanca.Integrante });
    }

    [Fact]
    public void SucessoesSeguidas_LevamAoLugarDaPrimeira()
    {
        DesignacaoNaBanca primeira = _banca.Titular("ana");
        _banca.Revogar(primeira, 1);
        _banca.Revogar(_banca.Titular("bruno", designadaNoDia: 2), 3);
        DesignacaoNaBanca terceira = _banca.Titular("carla", designadaNoDia: 4);

        LugarNoDia(terceira, 5).Should().Be(primeira.Id);
    }

    [Fact]
    public void VigenciaEncerrada_ESucedidaPelaQueComecaNoMesmoInstante()
    {
        DesignacaoNaBanca primeira = _banca.Titular("ana", ate: 5);
        DesignacaoNaBanca nova = _banca.Titular("bruno", designadaNoDia: 3, de: 5);

        LugarNoDia(primeira, 4).Should().Be(primeira.Id);
        LugarNoDia(nova, 5).Should().Be(primeira.Id);
    }

    [Fact]
    public void PresidenciaRevogadaERefeita_ConservaOLugarDeQuemAExerce()
    {
        DesignacaoNaBanca primeira = _banca.Titular("ana", FuncaoNaBanca.Presidencia);
        _banca.Revogar(primeira, 1);
        _banca.Titular("bruno", FuncaoNaBanca.Presidencia, designadaNoDia: 2);

        _banca.LugaresNoDia(3).LugarDeQuemExerceAPresidencia.Should().Be(primeira.Id);
    }

    [Theory]
    [InlineData(FuncaoNaBanca.Integrante, FuncaoNaBanca.VicePresidencia)]
    [InlineData(FuncaoNaBanca.VicePresidencia, FuncaoNaBanca.Integrante)]
    public void ViceEIntegrante_SucedemUmAoOutroComAFuncaoDaNova(FuncaoNaBanca encerrada, FuncaoNaBanca nova)
    {
        DesignacaoNaBanca ana = _banca.Titular("ana", encerrada);
        _banca.Revogar(ana, 1);
        DesignacaoNaBanca bruno = _banca.Titular("bruno", nova, designadaNoDia: 2);

        LugarNoDia(bruno, 3).Should().Be(ana.Id);
        _banca.LugaresNoDia(3).DaPessoa(bruno.Pessoa)!.FuncaoDoVoto.Should().Be(nova);
    }

    [Fact]
    public void EncerradaDeMesmaFuncao_TemPreferenciaSobreAMaisAntigaDeOutraFuncao()
    {
        DesignacaoNaBanca integrante = _banca.Titular("ana");
        DesignacaoNaBanca vice = _banca.Titular("bruno", FuncaoNaBanca.VicePresidencia, designadaNoDia: 1);
        _banca.Revogar(integrante, 2);
        _banca.Revogar(vice, 2);
        DesignacaoNaBanca novoVice = _banca.Titular("carla", FuncaoNaBanca.VicePresidencia, designadaNoDia: 3);

        LugarNoDia(novoVice, 4).Should().Be(vice.Id);
    }

    [Fact]
    public void PresidenciaEncerradaComUmIntegrante_NaoTrocamDeLugarEntreSi()
    {
        DesignacaoNaBanca presidencia = _banca.Titular("ana", FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca integrante = _banca.Titular("bruno", designadaNoDia: 1);
        _banca.Revogar(presidencia, 2);
        _banca.Revogar(integrante, 2);
        DesignacaoNaBanca primeiroNovo = _banca.Titular("carla", designadaNoDia: 3);
        DesignacaoNaBanca segundoNovo = _banca.Titular("davi", designadaNoDia: 4);
        DesignacaoNaBanca novaPresidencia = _banca.Titular("elisa", FuncaoNaBanca.Presidencia, designadaNoDia: 5);

        LugarNoDia(primeiroNovo, 6).Should().Be(integrante.Id);
        LugarNoDia(segundoNovo, 6).Should().Be(segundoNovo.Id);
        LugarNoDia(novaPresidencia, 6).Should().Be(presidencia.Id);
    }

    [Fact]
    public void NovaPresidencia_NaoSucedeIntegranteEncerrado()
    {
        _banca.Revogar(_banca.Titular("ana"), 1);
        DesignacaoNaBanca presidencia = _banca.Titular("bruno", FuncaoNaBanca.Presidencia, designadaNoDia: 2);

        LugarNoDia(presidencia, 3).Should().Be(presidencia.Id);
    }

    [Fact]
    public void DoisLugaresDeMesmaFuncao_FicamSeparadosECadaNovaSucedeUmDeles()
    {
        DesignacaoNaBanca ana = _banca.Titular("ana");
        DesignacaoNaBanca bruno = _banca.Titular("bruno", designadaNoDia: 1);
        _banca.LugaresNoDia(1).ComQuemVote.Select(static lugar => lugar.LugarId).Should().BeEquivalentTo([ana.Id, bruno.Id]);

        _banca.Revogar(bruno, 2);
        _banca.Revogar(ana, 2);
        DesignacaoNaBanca carla = _banca.Titular("carla", designadaNoDia: 3);
        DesignacaoNaBanca davi = _banca.Titular("davi", designadaNoDia: 4);

        LugarNoDia(carla, 5).Should().Be(ana.Id);
        LugarNoDia(davi, 5).Should().Be(bruno.Id);
    }

    [Fact]
    public void DesignacaoERevogacaoPosteriores_NaoMudamLugarJaCalculado()
    {
        DesignacaoNaBanca ana = _banca.Titular("ana");
        DesignacaoNaBanca bruno = _banca.Titular("bruno");
        DesignacaoNaBanca carla = _banca.Titular("carla", designadaNoDia: 1);
        Guid? antes = LugarNoDia(carla, 2);

        _banca.Revogar(ana, 3);
        DesignacaoNaBanca davi = _banca.Titular("davi", designadaNoDia: 4);

        antes.Should().Be(carla.Id);
        LugarNoDia(carla, 5).Should().Be(carla.Id);
        LugarNoDia(bruno, 5).Should().Be(bruno.Id);
        LugarNoDia(davi, 5).Should().Be(ana.Id);
    }

    [Fact]
    public void DesignacaoComInicioFuturo_NaoTomaOLugarDeQuemComecouAntes()
    {
        DesignacaoNaBanca ana = _banca.Titular("ana");
        DesignacaoNaBanca bruno = _banca.Titular("bruno");
        DesignacaoNaBanca futura = _banca.Titular("carla", designadaNoDia: 1, de: 10);
        _banca.Revogar(bruno, 2);
        DesignacaoNaBanca davi = _banca.Titular("davi", designadaNoDia: 3);
        Guid? antes = LugarNoDia(davi, 4);

        _banca.Revogar(ana, 5);

        antes.Should().Be(bruno.Id);
        LugarNoDia(davi, 10).Should().Be(bruno.Id);
        LugarNoDia(futura, 10).Should().Be(ana.Id);
    }

    [Fact]
    public void DesignacaoRevogadaAntesDeComecar_NaoOcupaLugar()
    {
        DesignacaoNaBanca ana = _banca.Titular("ana", ate: 5);
        _banca.Revogar(_banca.Titular("bruno", designadaNoDia: 1, de: 6), 2);
        DesignacaoNaBanca carla = _banca.Titular("carla", designadaNoDia: 7);

        LugarNoDia(carla, 8).Should().Be(ana.Id);
    }
}
