namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SubstituicaoDaPresidenciaTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly Guid _banca = Guid.NewGuid();
    private static PessoaDaBanca Autora => new("emissor", "conta");

    private DesignacaoNaBanca Designacao(FuncaoNaBanca funcao)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_banca, Autora, TitularidadeNaBanca.Titular, funcao, Inicio, Inicio.AddDays(3));
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Autora, Inicio);
        return designacao;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("x\0y")]
    public void ConferirSubstituicao_MotivoInvalidoEForaDaVigencia_AcumulaErros(string? motivo)
    {
        DesignacaoNaBanca presidente = Designacao(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = Designacao(FuncaoNaBanca.VicePresidencia);
        ComposicaoDaBanca composicao = new(_banca, [presidente, vice], []);
        Result<PeriodoDaSubstituicao> resultado = composicao.ConferirSubstituicao(presidente.Id, vice.Id, Inicio, Inicio.AddDays(4), motivo);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia,
            ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia, ComposicaoDaBancaErrorCodes.MotivoInvalido);
    }

    [Fact]
    public void ConferirSubstituicao_PeriodoInvalido_PreservaRecusasDePapeisEMotivo()
    {
        ComposicaoDaBanca composicao = new(_banca, [], []);
        Result<PeriodoDaSubstituicao> resultado = composicao.ConferirSubstituicao(Guid.NewGuid(), Guid.NewGuid(), Inicio, Inicio, "");
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstituidaNaoEPresidencia, ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice,
            ComposicaoDaBancaErrorCodes.PeriodoDaSubstituicaoInvalido,
            ComposicaoDaBancaErrorCodes.MotivoInvalido);
    }

    [Fact]
    public void RegistrarSubstituicao_DadosValidos_DevolveEntidadeIncluida()
    {
        DesignacaoNaBanca presidente = Designacao(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = Designacao(FuncaoNaBanca.VicePresidencia);
        ComposicaoDaBanca composicao = new(_banca, [presidente, vice], []);
        Result<SubstituicaoNaBanca> resultado = composicao.RegistrarSubstituicao(presidente.Id, vice.Id, PeriodoDaSubstituicao.Criar(Inicio, Inicio.AddDays(1)),
            Autora, TextoSensivelCifrado.Reidratar([1]), Inicio);
        resultado.IsSuccess.Should().BeTrue();
        composicao.Substituicoes.Should().ContainSingle().Which.Should().BeSameAs(resultado.Value);
    }

    private DesignacaoNaBanca DesignacaoComInicioFuturo(FuncaoNaBanca funcao)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_banca, Autora, TitularidadeNaBanca.Titular, funcao, Inicio.AddDays(10), Inicio.AddDays(20));
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Autora, Inicio);
        return designacao;
    }

    [Fact]
    public void ConferirSubstituicao_PresidenciaEViceComInicioFuturoEPeriodoDentroDaVigencia_Aceita()
    {
        DesignacaoNaBanca presidente = DesignacaoComInicioFuturo(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = DesignacaoComInicioFuturo(FuncaoNaBanca.VicePresidencia);
        ComposicaoDaBanca composicao = new(_banca, [presidente, vice], []);
        composicao.ConferirSubstituicao(presidente.Id, vice.Id, Inicio.AddDays(11), Inicio.AddDays(12), "motivo").IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ConferirSubstituicao_PeriodoAntesDoInicioDaVigenciaFutura_RecusaPeriodoForaDaVigencia()
    {
        DesignacaoNaBanca presidente = DesignacaoComInicioFuturo(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = DesignacaoComInicioFuturo(FuncaoNaBanca.VicePresidencia);
        ComposicaoDaBanca composicao = new(_banca, [presidente, vice], []);
        Result<PeriodoDaSubstituicao> resultado = composicao.ConferirSubstituicao(presidente.Id, vice.Id, Inicio.AddDays(1), Inicio.AddDays(2), "motivo");
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia, ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia);
    }

    [Fact]
    public void ConferirSubstituicao_PresidenciaRevogada_RecusaSubstituidaNaoEPresidencia()
    {
        DesignacaoNaBanca presidente = Designacao(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = Designacao(FuncaoNaBanca.VicePresidencia);
        presidente.Revogar(Autora, Inicio.AddDays(1)).IsSuccess.Should().BeTrue();
        ComposicaoDaBanca composicao = new(_banca, [presidente, vice], []);
        Result<PeriodoDaSubstituicao> resultado = composicao.ConferirSubstituicao(presidente.Id, vice.Id, Inicio.AddDays(1), Inicio.AddDays(2), "motivo");
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstituidaNaoEPresidencia);
    }

    [Fact]
    public void ConferirSubstituicao_ViceNaoRegistrada_RecusaSubstitutaNaoEVice()
    {
        DesignacaoNaBanca presidente = Designacao(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = DesignacaoNaBanca.Criar(_banca, Autora, TitularidadeNaBanca.Titular, FuncaoNaBanca.VicePresidencia, Inicio, Inicio.AddDays(3));
        ComposicaoDaBanca composicao = new(_banca, [presidente, vice], []);
        Result<PeriodoDaSubstituicao> resultado = composicao.ConferirSubstituicao(presidente.Id, vice.Id, Inicio.AddDays(1), Inicio.AddDays(2), "motivo");
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice);
    }
}
