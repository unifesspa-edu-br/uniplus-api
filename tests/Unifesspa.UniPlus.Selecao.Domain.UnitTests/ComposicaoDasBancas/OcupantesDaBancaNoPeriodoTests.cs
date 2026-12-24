namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static BancaDeTeste;

/// <summary>Quem ocupou lugar na banca em algum momento de um período, e de quando até quando.</summary>
public sealed class OcupantesDaBancaNoPeriodoTests
{
    private readonly BancaDeTeste _banca = new();
    private readonly DesignacaoNaBanca _presidencia;
    private readonly DesignacaoNaBanca _vice;
    private readonly DesignacaoNaBanca _integrante;
    private readonly DesignacaoNaBanca _suplente;

    public OcupantesDaBancaNoPeriodoTests()
    {
        _presidencia = _banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        _vice = _banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        _integrante = _banca.Titular("integrante");
        _suplente = _banca.Suplente("suplente");
    }

    private IReadOnlyList<LugarOcupado> Entre(int inicio, int fim) =>
        _banca.LugaresNoDia(fim).OcupantesEntre(Dia(inicio), Dia(fim));

    private IEnumerable<(DateTimeOffset De, DateTimeOffset Ate)> PeriodosDe(DesignacaoNaBanca designacao, int inicio, int fim) =>
        Entre(inicio, fim).Where(ocupacao => ocupacao.DesignacaoId == designacao.Id)
            .Select(ocupacao => (ocupacao.IntegrouDe, ocupacao.IntegrouAte));

    [Fact]
    public void OcupantesEntre_ComSubstituicoes_TrazTitularesESuplenteSemRepetirOVice()
    {
        _banca.Substituir(_presidencia, _vice, 1, 5);
        _banca.Substituir(_integrante, _suplente, 1, 5);

        Entre(0, 3).Should().BeEquivalentTo(
        [
            new LugarOcupado(_presidencia.Id, _presidencia.Id, Dia(0), Dia(3)), new LugarOcupado(_vice.Id, _vice.Id, Dia(0), Dia(3)),
            new LugarOcupado(_integrante.Id, _integrante.Id, Dia(0), Dia(3)), new LugarOcupado(_integrante.Id, _suplente.Id, Dia(1), Dia(3)),
        ]);
    }

    [Fact]
    public void OcupantesEntre_SubstituicaoEncerradaAntesDoFim_TrazOSuplenteNoPeriodoDela()
    {
        DesignacaoNaBanca nuncaSubstituiu = _banca.Suplente("outro-suplente");
        _banca.Substituir(_integrante, _suplente, 1, 2);

        PeriodosDe(_suplente, 0, 3).Should().Equal((Dia(1), Dia(2)));
        PeriodosDe(nuncaSubstituiu, 0, 3).Should().BeEmpty();
    }

    [Fact]
    public void OcupantesEntre_SubstituicaoComFimAntecipado_TerminaNaAntecipacao()
    {
        SubstituicaoNaBanca substituicao = _banca.Substituir(_integrante, _suplente, 1, 5);
        _banca.AnteciparFim(substituicao, 3);

        PeriodosDe(_suplente, 0, 6).Should().Equal((Dia(1), Dia(3)));
    }

    [Fact]
    public void OcupantesEntre_SubstituicaoCanceladaAntesDeComecar_NaoTrazOSuplente()
    {
        SubstituicaoNaBanca substituicao = _banca.Substituir(_integrante, _suplente, 3, 5, registradaNoDia: 1);
        _banca.AnteciparFim(substituicao, 2);

        PeriodosDe(_suplente, 0, 6).Should().BeEmpty();
    }

    [Fact]
    public void OcupantesEntre_SubstituicaoRegistradaComAtraso_ContaDesdeORegistro()
    {
        _banca.Substituir(_integrante, _suplente, 1, 5, registradaNoDia: 3);

        PeriodosDe(_suplente, 0, 6).Should().Equal((Dia(3), Dia(5)));
    }

    [Fact]
    public void OcupantesEntre_DesignacaoRegistradaDepoisDoInicioComVigenciaRetroativa_ContaDesdeORegistro()
    {
        DesignacaoNaBanca atrasada = _banca.Titular("atrasada", designadaNoDia: 2, de: 0);

        PeriodosDe(atrasada, 1, 4).Should().Equal((Dia(2), Dia(4)));
    }

    [Fact]
    public void OcupantesEntre_SaidaNoInstanteDoInicio_FicaFora()
    {
        _banca.Revogar(_integrante, 1);

        PeriodosDe(_integrante, 1, 3).Should().BeEmpty();
        PeriodosDe(_integrante, 0, 3).Should().Equal((Dia(0), Dia(1)));
    }

    [Fact]
    public void OcupantesEntre_EntradaNoInstanteDoFim_FicaDentro()
    {
        DesignacaoNaBanca nova = _banca.Titular("nova", designadaNoDia: 3);

        PeriodosDe(nova, 0, 3).Should().Equal((Dia(3), Dia(3)));
    }
}
