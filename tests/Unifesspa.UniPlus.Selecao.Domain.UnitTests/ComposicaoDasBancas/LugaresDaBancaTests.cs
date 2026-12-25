namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Quem vota, por qual lugar e com qual função (UNI-REQ-0276 e UNI-REQ-0648).</summary>
public sealed class LugaresDaBancaTests
{
    private readonly BancaDeTeste _banca = new();
    private readonly DesignacaoNaBanca _presidencia;
    private readonly DesignacaoNaBanca _vice;
    private readonly DesignacaoNaBanca _integrante;
    private readonly DesignacaoNaBanca _suplente;

    public LugaresDaBancaTests()
    {
        _presidencia = _banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        _vice = _banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        _integrante = _banca.Titular("integrante");
        _suplente = _banca.Suplente("suplente");
    }

    private static LugarDeVoto ProprioLugar(DesignacaoNaBanca titular) => new(titular.Id, titular.Id, titular.FuncaoNaBanca);

    [Fact]
    public void DaPessoa_TitularNaoSubstituido_VotaPeloProprioLugarComAFuncaoDele()
    {
        LugaresDaBanca lugares = _banca.LugaresNoDia(1);

        lugares.DaPessoa(_presidencia.Pessoa).Should().Be(ProprioLugar(_presidencia));
        lugares.DaPessoa(_vice.Pessoa).Should().Be(ProprioLugar(_vice));
        lugares.DaPessoa(_integrante.Pessoa).Should().Be(ProprioLugar(_integrante));
        lugares.LugarDeQuemExerceAPresidencia.Should().Be(_presidencia.Id);
        lugares.ComQuemVote.Select(static lugar => lugar.LugarId).Should().BeEquivalentTo([_presidencia.Id, _vice.Id, _integrante.Id]);
    }

    [Fact(DisplayName = "Os lugares são da banca da composição, antes e depois de considerar os votos já dados")]
    public void BancaId_ContinuaODaComposicaoComOsVotosDados()
    {
        _banca.Substituir(_presidencia, _vice, 1, 5);
        LugaresDaBanca lugares = _banca.LugaresNoDia(2);

        LugaresDaBanca comOsVotos = lugares.ComOsVotosDados(new Dictionary<Guid, PessoaDaBanca> { [_vice.Id] = _suplente.Pessoa });

        comOsVotos.Should().NotBeSameAs(lugares);
        (lugares.BancaId, comOsVotos.BancaId).Should().Be((_banca.Id, _banca.Id));
    }

    [Fact]
    public void DaPessoa_ReconheceAContaMesmoComOutroNome() =>
        _banca.LugaresNoDia(1).DaPessoa(new("emissor", "integrante", "Outro Nome")).Should().Be(ProprioLugar(_integrante));

    [Theory]
    [InlineData("emissor", "suplente")]
    [InlineData("emissor", "pessoa-de-fora")]
    [InlineData("outro-emissor", "integrante")]
    public void DaPessoa_SuplenteSemSubstituirOuPessoaDeFora_NaoVota(string emissor, string conta) =>
        _banca.LugaresNoDia(1).DaPessoa(new(emissor, conta)).Should().BeNull();

    [Fact]
    public void DaPessoa_ViceSubstituindoAPresidencia_VotaPeloProprioLugarEAPresidenciaNaoVota()
    {
        _banca.Substituir(_presidencia, _vice, 1, 5);

        LugaresDaBanca lugares = _banca.LugaresNoDia(2);

        lugares.DaPessoa(_vice.Pessoa).Should().Be(ProprioLugar(_vice));
        lugares.DaPessoa(_presidencia.Pessoa).Should().BeNull();
        lugares.LugarDeQuemExerceAPresidencia.Should().Be(_vice.Id);
        lugares.ComQuemVote.Select(static lugar => lugar.LugarId).Should().BeEquivalentTo([_vice.Id, _integrante.Id]);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void LugarDeQuemExerceAPresidencia_EODoViceSoDuranteASubstituicao(int dia, bool viceExerce)
    {
        _banca.Substituir(_presidencia, _vice, 1, 5);

        LugaresDaBanca lugares = _banca.LugaresNoDia(dia);

        lugares.LugarDeQuemExerceAPresidencia.Should().Be(viceExerce ? _vice.Id : _presidencia.Id);
        lugares.ComQuemVote.Select(static lugar => lugar.LugarId).Contains(_presidencia.Id).Should().Be(!viceExerce);
    }

    [Fact]
    public void DaPessoa_SuplenteDeIntegrante_VotaPeloLugarDoTitularEOTitularNaoVota()
    {
        _banca.Substituir(_integrante, _suplente, 1, 5);

        LugaresDaBanca lugares = _banca.LugaresNoDia(2);

        lugares.DaPessoa(_suplente.Pessoa).Should().Be(new LugarDeVoto(_integrante.Id, _suplente.Id, FuncaoNaBanca.Integrante));
        lugares.DaPessoa(_integrante.Pessoa).Should().BeNull();
        lugares.ComQuemVote.Select(static lugar => lugar.LugarId).Should().BeEquivalentTo([_presidencia.Id, _vice.Id, _integrante.Id]);
    }

    [Fact]
    public void DaPessoa_SuplenteDoVice_VotaPeloLugarDoViceComoVicePresidencia()
    {
        _banca.Substituir(_vice, _suplente, 1, 5);

        LugaresDaBanca lugares = _banca.LugaresNoDia(2);

        lugares.DaPessoa(_suplente.Pessoa).Should().Be(new LugarDeVoto(_vice.Id, _suplente.Id, FuncaoNaBanca.VicePresidencia));
        lugares.DaPessoa(_vice.Pessoa).Should().BeNull();
        lugares.LugarDeQuemExerceAPresidencia.Should().Be(_presidencia.Id);
    }

    [Fact]
    public void DaPessoa_SuplenteDoViceEnquantoOViceExerceAPresidencia_VotaPeloLugarDaPresidenciaComoIntegrante()
    {
        _banca.Substituir(_vice, _suplente, 1, 5);
        _banca.Substituir(_presidencia, _vice, 1, 5);

        LugaresDaBanca lugares = _banca.LugaresNoDia(2);

        lugares.DaPessoa(_suplente.Pessoa).Should().Be(new LugarDeVoto(_presidencia.Id, _suplente.Id, FuncaoNaBanca.Integrante));
        lugares.DaPessoa(_vice.Pessoa).Should().Be(ProprioLugar(_vice));
        lugares.DaPessoa(_presidencia.Pessoa).Should().BeNull();
        lugares.LugarDeQuemExerceAPresidencia.Should().Be(_vice.Id);
        lugares.ComQuemVote.Select(static lugar => lugar.LugarId).Should().BeEquivalentTo([_presidencia.Id, _vice.Id, _integrante.Id]);
    }

    [Fact]
    public void LugarDeQuemExerceAPresidencia_PresidenciaRevogadaSemSucessora_NaoHaQuemExerca()
    {
        _banca.Substituir(_presidencia, _vice, 1, 5);
        _banca.Revogar(_presidencia, 2);

        LugaresDaBanca lugares = _banca.LugaresNoDia(3);

        lugares.LugarDeQuemExerceAPresidencia.Should().BeNull();
        lugares.ComQuemVote.Select(static lugar => lugar.LugarId).Should().BeEquivalentTo([_vice.Id, _integrante.Id]);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    [InlineData(5, 2)]
    public void TitularesQueFaltam_DescontaOsTitularesDesignadosSemContarOSuplente(int integrantes, int faltam) =>
        _banca.LugaresNoDia(1).TitularesQueFaltam(integrantes).Should().Be(faltam);

    [Fact]
    public void TitularesQueFaltam_TitularesSubstituidos_NaoContamComoFalta()
    {
        _banca.Substituir(_presidencia, _vice, 1, 5);
        _banca.Substituir(_integrante, _suplente, 1, 5);

        _banca.LugaresNoDia(2).TitularesQueFaltam(3).Should().Be(0);
    }

    [Fact]
    public void TitularesQueFaltam_RevogadaEmMontagemOuComVigenciaFutura_ContamComoFalta()
    {
        _banca.Revogar(_integrante, 1);
        _banca.TitularEmMontagem("em-montagem");
        _banca.Titular("futura", designadaNoDia: 1, de: 8);

        _banca.LugaresNoDia(2).TitularesQueFaltam(4).Should().Be(2);
        _banca.LugaresNoDia(8).TitularesQueFaltam(4).Should().Be(1);
    }
}
