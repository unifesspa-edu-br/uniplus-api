namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ReservaDoRecursoTests
{
    private readonly BancaDeTeste _banca = new();

    [Fact]
    public void Calcular_SemCriterioEmRecursoDeChamadaNaMesmaBanca_ReservaAQuemAvaliou()
    {
        DesignacaoNaBanca autora = _banca.Titular("autora");
        ReservaDoRecurso reserva = Calcular(null, true, Parecer(autora.Id, _banca.Id));
        reserva.Situacao.Should().Be(SituacaoDaReservaDoRecurso.Reservado);
        reserva.Designacao.Should().BeSameAs(autora);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Calcular_SemCriterioForaDaChamadaNaMesmaBanca_FicaLivre(bool chamada, bool mesmaBanca)
    {
        DesignacaoNaBanca autora = _banca.Titular("autora");
        Calcular(null, chamada, Parecer(autora.Id, mesmaBanca ? _banca.Id : Guid.NewGuid()))
            .Situacao.Should().Be(SituacaoDaReservaDoRecurso.Livre);
    }

    [Fact]
    public void Calcular_CriterioDeclaradoPrevaleceSobreRegraDaChamada_FicaLivre()
    {
        DesignacaoNaBanca autora = _banca.Titular("autora");
        Calcular(CriterioDeAtribuicaoDoRecurso.SemPreferencia, true, Parecer(autora.Id, _banca.Id))
            .Situacao.Should().Be(SituacaoDaReservaDoRecurso.Livre);
    }

    [Fact]
    public void Calcular_QuemAvaliouFoiSubstituida_ReservaAQuemRespondePorEla()
    {
        DesignacaoNaBanca autora = _banca.Titular("autora");
        DesignacaoNaBanca substituta = _banca.Suplente("substituta");
        _banca.Substituir(autora, substituta, 1, 20);
        ReservaDoRecurso reserva = Calcular(CriterioDeAtribuicaoDoRecurso.QuemAvaliou, false, Parecer(autora.Id, _banca.Id));
        reserva.Situacao.Should().Be(SituacaoDaReservaDoRecurso.Reservado);
        reserva.Designacao.Should().BeSameAs(substituta);
    }

    [Fact]
    public void Calcular_QuemAvaliouSemPessoaQueResponda_ReservaSemPessoaApta()
    {
        DesignacaoNaBanca autora = _banca.Titular("autora", ate: 5);
        Calcular(CriterioDeAtribuicaoDoRecurso.QuemAvaliou, false, Parecer(autora.Id, _banca.Id))
            .Situacao.Should().Be(SituacaoDaReservaDoRecurso.ReservadoSemPessoaApta);
    }

    [Fact]
    public void Calcular_QuemAvaliouEmOutraBanca_FicaLivre()
    {
        Calcular(CriterioDeAtribuicaoDoRecurso.QuemAvaliou, false, Parecer(Guid.NewGuid(), Guid.NewGuid()))
            .Situacao.Should().Be(SituacaoDaReservaDoRecurso.Livre);
    }

    [Fact]
    public void Calcular_QuemAvaliouSemParecer_FicaLivre()
    {
        Calcular(CriterioDeAtribuicaoDoRecurso.QuemAvaliou, false, ParecerDaDecisaoContestada.SemParecer)
            .Situacao.Should().Be(SituacaoDaReservaDoRecurso.Livre);
    }

    [Fact]
    public void Calcular_QuemAvaliouComParecerDesconhecido_ExigeDesignacao()
    {
        Calcular(CriterioDeAtribuicaoDoRecurso.QuemAvaliou, false, ParecerDaDecisaoContestada.Desconhecido)
            .Situacao.Should().Be(SituacaoDaReservaDoRecurso.SoPorDesignacao);
    }

    [Theory]
    [InlineData(CriterioDeAtribuicaoDoRecurso.SomenteOutroAvaliador)]
    [InlineData(CriterioDeAtribuicaoDoRecurso.SemPreferencia)]
    [InlineData(null)]
    public void Calcular_OutroCriterioOuNenhum_FicaLivre(CriterioDeAtribuicaoDoRecurso? criterio)
    {
        Calcular(criterio, false, ParecerDaDecisaoContestada.Desconhecido)
            .Situacao.Should().Be(SituacaoDaReservaDoRecurso.Livre);
    }

    private ReservaDoRecurso Calcular(CriterioDeAtribuicaoDoRecurso? criterio, bool chamada, ParecerDaDecisaoContestada parecer) =>
        ReservaDoRecurso.Calcular(criterio, chamada, _banca.Id, parecer, _banca.LugaresNoDia(10));

    private static ParecerDaDecisaoContestada Parecer(Guid designacao, Guid banca) =>
        ParecerDaDecisaoContestada.Conhecido(new(Guid.NewGuid(), Guid.NewGuid(), designacao, banca, BancaDeTeste.Dia(1)));
}
