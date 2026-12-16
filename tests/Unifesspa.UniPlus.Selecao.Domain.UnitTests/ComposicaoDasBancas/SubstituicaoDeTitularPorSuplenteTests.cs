namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Banca = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

public sealed class SubstituicaoDeTitularPorSuplenteTests
{
    private const string Motivo = "Afastamento da pessoa titular por licença.";
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly Guid _banca = Guid.NewGuid();
    private static PessoaDaBanca Autora => new("emissor", "conta");

    private DesignacaoNaBanca Designacao(TitularidadeNaBanca titularidade, FuncaoNaBanca funcao, int fim = 10)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_banca, Autora, titularidade, funcao, Inicio, Inicio.AddDays(fim));
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Autora, Inicio);
        return designacao;
    }

    private DesignacaoNaBanca Titular(int fim = 10) => Designacao(TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, fim);

    private DesignacaoNaBanca Suplente(int fim = 10) => Designacao(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, fim);

    private Result<PeriodoDaSubstituicao> Conferir(DesignacaoNaBanca[] designacoes, SubstituicaoNaBanca[] substituicoes,
        (Guid Substituida, Guid Substituta) papeis, string motivo, AtuacaoEmBancaParalela.Contexto? paralelas = null) =>
        new ComposicaoDaBanca(_banca, designacoes, substituicoes)
            .ConferirSubstituicao(papeis.Substituida, papeis.Substituta, Inicio.AddDays(2), Inicio.AddDays(6), motivo, paralelas);

    private static IEnumerable<string> Codigos(Result<PeriodoDaSubstituicao> resultado) => resultado.Errors.Select(e => e.Error.Code);

    private AtuacaoEmBancaParalela.Contexto ComAtuacaoParalela()
    {
        Guid fase = Guid.NewGuid();
        Banca atual = new(_banca, fase, null, TipoDeBanca.AnaliseDocumental, new FiltroDeModalidades(true, ["PPI"]));
        Banca outra = atual with { BancaId = Guid.NewGuid() };
        return new(atual, [new(outra, Inicio, null)]);
    }

    [Fact]
    public void Conferir_TitularSubstituidoPorSuplenteDaBanca_Aceita()
    {
        DesignacaoNaBanca titular = Titular();
        DesignacaoNaBanca suplente = Suplente();
        Conferir([titular, suplente], [], (titular.Id, suplente.Id), Motivo).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Registrar_TitularPorSuplente_IncluiASubstituicao()
    {
        DesignacaoNaBanca titular = Titular();
        DesignacaoNaBanca suplente = Suplente();
        ComposicaoDaBanca composicao = new(_banca, [titular, suplente], []);
        Result<SubstituicaoNaBanca> resultado = composicao.RegistrarSubstituicao(titular.Id, suplente.Id,
            PeriodoDaSubstituicao.Criar(Inicio.AddDays(1), Inicio.AddDays(2)), Autora, TextoSensivelCifrado.Reidratar([1]), Inicio);
        resultado.IsSuccess.Should().BeTrue();
        composicao.Substituicoes.Should().ContainSingle().Which.DesignacaoSubstitutaId.Should().Be(suplente.Id);
    }

    [Fact]
    public void Conferir_SubstitutoQueNaoESuplente_RecusaSubstitutaNaoESuplente()
    {
        DesignacaoNaBanca titular = Titular();
        DesignacaoNaBanca outroTitular = Titular();
        Codigos(Conferir([titular, outroTitular], [], (titular.Id, outroTitular.Id), Motivo))
            .Should().Equal(ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente);
    }

    [Fact]
    public void Conferir_SuplenteNaoRegistrado_RecusaSubstitutaNaoESuplente()
    {
        DesignacaoNaBanca titular = Titular();
        DesignacaoNaBanca suplente = DesignacaoNaBanca.Criar(_banca, Autora, TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, Inicio, Inicio.AddDays(10));
        Codigos(Conferir([titular, suplente], [], (titular.Id, suplente.Id), Motivo))
            .Should().Equal(ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente);
    }

    [Fact]
    public void Conferir_SubstituidaSuplente_RecusaSubstituidaNaoETitular()
    {
        DesignacaoNaBanca suplente = Suplente();
        DesignacaoNaBanca outroSuplente = Suplente();
        Codigos(Conferir([suplente, outroSuplente], [], (suplente.Id, outroSuplente.Id), Motivo))
            .Should().Equal(ComposicaoDaBancaErrorCodes.SubstituidaNaoETitular);
    }

    [Fact]
    public void Conferir_PresidenciaSubstituidaPorSuplente_RecusaSubstitutaNaoEVice()
    {
        DesignacaoNaBanca presidencia = Designacao(TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca suplente = Suplente();
        Codigos(Conferir([presidencia, suplente], [], (presidencia.Id, suplente.Id), Motivo))
            .Should().Equal(ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice);
    }

    [Fact]
    public void Conferir_TitularComumSubstituidoPelaVice_RecusaSubstitutaNaoESuplente()
    {
        DesignacaoNaBanca titular = Titular();
        DesignacaoNaBanca vice = Designacao(TitularidadeNaBanca.Titular, FuncaoNaBanca.VicePresidencia);
        Codigos(Conferir([titular, vice], [], (titular.Id, vice.Id), Motivo))
            .Should().Equal(ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente);
    }

    [Fact]
    public void Conferir_SuplenteComVigenciaMenorQueOPeriodo_RecusaPeriodoForaDaVigencia()
    {
        DesignacaoNaBanca titular = Titular();
        DesignacaoNaBanca suplente = Suplente(3);
        Codigos(Conferir([titular, suplente], [], (titular.Id, suplente.Id), Motivo))
            .Should().Equal(ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia);
    }

    [Fact]
    public void Conferir_PapeisPeriodoParalelaEMotivoRecusados_AcumulaNaOrdemDeEntrada()
    {
        DesignacaoNaBanca suplente = Suplente();
        DesignacaoNaBanca titular = Titular();
        SubstituicaoNaBanca anterior = SubstituicaoNaBanca.Criar(_banca, suplente.Id, titular.Id,
            PeriodoDaSubstituicao.Criar(Inicio.AddDays(1), Inicio.AddDays(5)), Autora, TextoSensivelCifrado.Reidratar([1]), Inicio);
        Codigos(Conferir([suplente, titular], [anterior], (suplente.Id, titular.Id), "", ComAtuacaoParalela())).Should().Equal(
            ComposicaoDaBancaErrorCodes.SubstituidaNaoETitular, ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente,
            ComposicaoDaBancaErrorCodes.PeriodoSobreposto, ComposicaoDaBancaErrorCodes.PeriodoSobreposto,
            ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo, ComposicaoDaBancaErrorCodes.MotivoInvalido);
    }

    [Fact]
    public void Conferir_VigenciaCurtaSobreposicaoParalelaEMotivo_AcumulaNaOrdemDeEntrada()
    {
        DesignacaoNaBanca titular = Titular(3);
        DesignacaoNaBanca suplente = Suplente(3);
        SubstituicaoNaBanca anterior = SubstituicaoNaBanca.Criar(_banca, titular.Id, suplente.Id,
            PeriodoDaSubstituicao.Criar(Inicio.AddDays(1), Inicio.AddDays(5)), Autora, TextoSensivelCifrado.Reidratar([1]), Inicio);
        Codigos(Conferir([titular, suplente], [anterior], (titular.Id, suplente.Id), " ", ComAtuacaoParalela())).Should().Equal(
            ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia, ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia,
            ComposicaoDaBancaErrorCodes.PeriodoSobreposto, ComposicaoDaBancaErrorCodes.PeriodoSobreposto,
            ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo, ComposicaoDaBancaErrorCodes.MotivoInvalido);
    }
}
