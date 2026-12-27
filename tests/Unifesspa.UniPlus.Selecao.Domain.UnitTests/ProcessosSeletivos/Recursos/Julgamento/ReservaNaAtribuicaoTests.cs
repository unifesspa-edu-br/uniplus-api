namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ReservaNaAtribuicaoTests
{
    private readonly JulgamentoDeTeste _teste = new(JulgamentoDeTeste.UmaSoPessoaDecide);

    [Fact]
    public void Assumir_ReservaDeOutraPessoa_RecusaComoRecursoIndisponivel()
    {
        AtuacaoNoJulgamento atuacao = Atuacao(_teste.Vice) with { Reserva = Reserva(_teste.Integrante) };
        _teste.Julgamento.PodeAssumir(atuacao).Should().BeFalse();
        _teste.Julgamento.Assumir(atuacao).Errors.Select(e => e.Error.Code)
            .Should().Contain(JulgamentoDeRecursoErrorCodes.JaAtribuido);
        _teste.Julgamento.Assumir(Atuacao(_teste.Integrante) with { Reserva = Reserva(_teste.Integrante) }).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void Atribuir_Livre_PermiteComQualquerDeclaracao(bool? permite)
    {
        AtuacaoNoJulgamento atuacao = Atuacao(_teste.Presidencia) with { PresidenciaPodeRedesignarRecurso = permite };
        _teste.Julgamento.PodeSerAtribuidoA(atuacao, _teste.Integrante).Should().BeTrue();
        _teste.Julgamento.Atribuir(atuacao, _teste.Integrante, null, JulgamentoDeTeste.JustificativaCifrada).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void Atribuir_ReservadoOuAtribuido_RespeitaDeclaracao(bool? permite)
    {
        AtuacaoNoJulgamento atuacao = Atuacao(_teste.Presidencia) with
        { Reserva = Reserva(_teste.Integrante), PresidenciaPodeRedesignarRecurso = permite };
        _teste.Julgamento.PodeSerAtribuidoA(atuacao, _teste.Vice).Should().Be(permite != false);
        _teste.Atribuir(_teste.Integrante).IsSuccess.Should().BeTrue();
        _teste.Julgamento.PodeSerAtribuidoA(atuacao, _teste.Vice).Should().Be(permite != false);
        Result<AtribuicaoDoJulgamento> resultado = _teste.Julgamento.Atribuir(atuacao, _teste.Vice, _teste.Julgamento.AtribuicaoVigente!.Id, JulgamentoDeTeste.JustificativaCifrada);
        resultado.IsSuccess.Should().Be(permite != false);
        if (permite == false) { resultado.Errors.Select(e => e.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.RedesignacaoNaoPermitida); }
    }

    [Fact]
    public void AssumirEAtribuir_SomenteOutroAvaliador_RecusaQuemAvaliouEODesconhecido()
    {
        AtuacaoNoJulgamento atuacao = Atuacao(_teste.Integrante) with
        { Criterio = CriterioDeAtribuicaoDoRecurso.SomenteOutroAvaliador, QuemAvaliou = QuemAvaliou.Conhecido([_teste.Integrante.Pessoa]) };
        _teste.Julgamento.PodeAssumir(atuacao).Should().BeFalse();
        _teste.Julgamento.Assumir(atuacao).Errors.Select(e => e.Error.Code).Should().Equal(JulgamentoDeRecursoErrorCodes.ExigeOutroAvaliador);
        _teste.Julgamento.PodeSerAtribuidoA(atuacao, _teste.Integrante).Should().BeFalse();
        _teste.Julgamento.Atribuir(atuacao, _teste.Integrante, null, JulgamentoDeTeste.JustificativaCifrada).Errors.Select(e => e.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.ExigeOutroAvaliador);
        _teste.Julgamento.PodeAssumir(atuacao with { QuemAvaliou = QuemAvaliou.Desconhecido }).Should().BeFalse();
        _teste.Julgamento.PodeSerAtribuidoA(atuacao with { QuemAvaliou = QuemAvaliou.Desconhecido }, _teste.Vice).Should().BeFalse();
    }

    [Fact]
    public void Assumir_QuemEstaComORecursoFoiSubstituido_SubstitutoAssumeEmNovaAtribuicao()
    {
        _teste.Assumir(_teste.Integrante).IsSuccess.Should().BeTrue();
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 20);
        AtribuicaoDoJulgamento anterior = _teste.Julgamento.AtribuicaoVigente!;
        Result<AtribuicaoDoJulgamento> resultado = _teste.Julgamento.Assumir(Atuacao(_teste.Suplente));
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.AtribuicaoAnteriorId.Should().Be(anterior.Id);
        resultado.Value.AssumidaPorSubstituicao.Should().BeTrue();
    }

    [Fact]
    public void Assumir_SubstitutoComReservaDeOutraPessoa_Assume()
    {
        _teste.Assumir(_teste.Integrante).IsSuccess.Should().BeTrue();
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 20);
        AtuacaoNoJulgamento atuacao = Atuacao(_teste.Suplente) with { Reserva = Reserva(_teste.Vice) };
        _teste.Julgamento.PodeAssumir(atuacao).Should().BeTrue();
        _teste.Julgamento.Assumir(atuacao).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Assumir_ReservaPorSubstituicaoSemEscolha_Assume()
    {
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 20);
        ReservaDoRecurso reserva = Reserva(_teste.Integrante);
        AtuacaoNoJulgamento atuacao = Atuacao(_teste.Suplente) with { Reserva = reserva, Distribuicao = JulgamentoDeTeste.Distribuicao("MANUAL") };
        reserva.PorSubstituicao.Should().BeTrue();
        _teste.Julgamento.Assumir(atuacao).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Atribuir_SubstitutoDeQuemEstaComORecurso_PermiteSemRedesignacao()
    {
        _teste.Assumir(_teste.Integrante).IsSuccess.Should().BeTrue();
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 20);
        AtuacaoNoJulgamento atuacao = Atuacao(_teste.Presidencia) with { PresidenciaPodeRedesignarRecurso = false };
        _teste.Julgamento.Atribuir(atuacao, _teste.Suplente, _teste.Julgamento.AtribuicaoVigente!.Id, JulgamentoDeTeste.JustificativaCifrada).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Assumir_SemPessoaAptaOuSoPorDesignacao_Recusa()
    {
        DesignacaoNaBanca semPessoa = _teste.Banca.Titular("pessoa", ate: 1);
        ParecerDaDecisaoContestada parecer = ParecerDaDecisaoContestada.Conhecido(new(Guid.NewGuid(), Guid.NewGuid(), semPessoa.Id, _teste.Banca.Id, BancaDeTeste.Dia(0)));
        ReservaDoRecurso reserva = ReservaDoRecurso.Calcular(CriterioDeAtribuicaoDoRecurso.QuemAvaliou, false, _teste.Banca.Id, parecer, _teste.Banca.LugaresNoDia(1));
        ReservaDoRecurso desconhecida = ReservaDoRecurso.Calcular(CriterioDeAtribuicaoDoRecurso.QuemAvaliou, false, _teste.Banca.Id,
            ParecerDaDecisaoContestada.Desconhecido, _teste.Banca.LugaresNoDia(1));
        _teste.Julgamento.Assumir(Atuacao(_teste.Vice) with { Reserva = reserva }).Errors.Select(e => e.Error.Code).Should().Equal(JulgamentoDeRecursoErrorCodes.NaoPermiteAssumir);
        _teste.Julgamento.Assumir(Atuacao(_teste.Vice) with { Reserva = desconhecida }).Errors.Select(e => e.Error.Code).Should().Equal(JulgamentoDeRecursoErrorCodes.NaoPermiteAssumir);
        AtuacaoNoJulgamento atuacao = Atuacao(_teste.Presidencia) with { Reserva = desconhecida, PresidenciaPodeRedesignarRecurso = false };
        _teste.Julgamento.Atribuir(atuacao, _teste.Vice, null, JulgamentoDeTeste.JustificativaCifrada).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Atribuir_ParaPessoaDaReserva_ComRedesignacaoProibida_Permite()
    {
        AtuacaoNoJulgamento atuacao = Atuacao(_teste.Presidencia) with { Reserva = Reserva(_teste.Integrante), PresidenciaPodeRedesignarRecurso = false };
        _teste.Julgamento.Atribuir(atuacao, _teste.Integrante, null, JulgamentoDeTeste.JustificativaCifrada).IsSuccess.Should().BeTrue();
    }

    private AtuacaoNoJulgamento Atuacao(DesignacaoNaBanca pessoa) => _teste.Atuacao(pessoa);

    private ReservaDoRecurso Reserva(DesignacaoNaBanca pessoa) => ReservaDoRecurso.Calcular(
        CriterioDeAtribuicaoDoRecurso.QuemAvaliou, false, _teste.Banca.Id,
        ParecerDaDecisaoContestada.Conhecido(new(Guid.NewGuid(), Guid.NewGuid(), pessoa.Id, _teste.Banca.Id, BancaDeTeste.Dia(0))),
        _teste.Banca.LugaresNoDia(1));
}
