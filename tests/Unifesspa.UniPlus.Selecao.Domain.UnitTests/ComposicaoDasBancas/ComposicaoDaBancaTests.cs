namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ComposicaoDaBancaTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const string MotivoDoAfastamento = "Afastamento da pessoa titular por licença.";
    private readonly Guid _banca = Guid.NewGuid();
    private static PessoaDaBanca Autora => new("emissor", "conta");
    private static TextoSensivelCifrado Motivo => TextoSensivelCifrado.Reidratar([1, 2]);
    private static PeriodoDaSubstituicao Periodo(int inicio, int fim) => PeriodoDaSubstituicao.Criar(Inicio.AddDays(inicio), Inicio.AddDays(fim));

    private DesignacaoNaBanca Designacao(FuncaoNaBanca funcao, int fim = 10)
    {
        DesignacaoNaBanca d = DesignacaoNaBanca.Criar(_banca, Autora, TitularidadeNaBanca.Titular, funcao, Inicio, Inicio.AddDays(fim));
        d.Designar(Guid.NewGuid(), Guid.NewGuid(), Autora, Inicio);
        return d;
    }

    private SubstituicaoNaBanca Substituicao(Guid presidencia, Guid vice, int inicio, int fim) =>
        SubstituicaoNaBanca.Criar(_banca, presidencia, vice, Periodo(inicio, fim), Autora, Motivo, Inicio);

    [Fact]
    public void Revogar_ComSubstituicoes_EncerraSomenteAsQueAindaTemEfeito()
    {
        DesignacaoNaBanca presidencia = Designacao(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = Designacao(FuncaoNaBanca.VicePresidencia);
        SubstituicaoNaBanca[] substituicoes = [Substituicao(presidencia.Id, vice.Id, 1, 6), Substituicao(presidencia.Id, vice.Id, 5, 7),
            Substituicao(presidencia.Id, vice.Id, 4, 8), Substituicao(presidencia.Id, vice.Id, 1, 3), Substituicao(presidencia.Id, vice.Id, 7, 9)];
        substituicoes[4].AnteciparFim(Inicio.AddDays(6));
        ComposicaoDaBanca composicao = new(_banca, [presidencia, vice], substituicoes);
        composicao.Revogar(presidencia.Id, Autora, Inicio.AddDays(4)).IsSuccess.Should().BeTrue();
        substituicoes.Select(s => s.EncerradaEm).Should().Equal(Inicio.AddDays(4), Inicio.AddDays(5), Inicio.AddDays(4), Inicio.AddDays(3), Inicio.AddDays(7));
    }

    [Fact]
    public void RegistrarSubstituicao_CoberturaESobreposicoesInvalidas_AcumulaNaOrdem()
    {
        DesignacaoNaBanca presidencia = Designacao(FuncaoNaBanca.Presidencia, 3);
        DesignacaoNaBanca vice = Designacao(FuncaoNaBanca.VicePresidencia, 3);
        SubstituicaoNaBanca anterior = Substituicao(presidencia.Id, vice.Id, 1, 5);
        ComposicaoDaBanca composicao = new(_banca, [presidencia, vice], [anterior]);
        Result<PeriodoDaSubstituicao> resultado = composicao.ConferirSubstituicao(presidencia.Id, vice.Id, Inicio.AddDays(2), Inicio.AddDays(6), MotivoDoAfastamento, null);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia,
            ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia, ComposicaoDaBancaErrorCodes.PeriodoSobreposto, ComposicaoDaBancaErrorCodes.PeriodoSobreposto);
        composicao.Substituicoes.Should().ContainSingle();
    }

    [Fact]
    public void RegistrarSubstituicao_PapeisTrocadosEPeriodoSobreposto_AcumulaAsRecusas()
    {
        DesignacaoNaBanca presidencia = Designacao(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = Designacao(FuncaoNaBanca.VicePresidencia);
        SubstituicaoNaBanca anterior = Substituicao(vice.Id, presidencia.Id, 1, 5);
        ComposicaoDaBanca composicao = new(_banca, [presidencia, vice], [anterior]);
        Result<PeriodoDaSubstituicao> resultado = composicao.ConferirSubstituicao(vice.Id, presidencia.Id, Inicio.AddDays(2), Inicio.AddDays(6), MotivoDoAfastamento, null);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente,
            ComposicaoDaBancaErrorCodes.PeriodoSobreposto, ComposicaoDaBancaErrorCodes.PeriodoSobreposto);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public void RegistrarSubstituicao_PeriodoInvalidoEPapeisRecusados_AcumulaNaOrdem(int fim)
    {
        DesignacaoNaBanca presidencia = Designacao(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = Designacao(FuncaoNaBanca.VicePresidencia);
        SubstituicaoNaBanca anterior = Substituicao(vice.Id, presidencia.Id, 1, 5);
        ComposicaoDaBanca composicao = new(_banca, [presidencia, vice], [anterior]);

        Result<PeriodoDaSubstituicao> resultado = composicao.ConferirSubstituicao(vice.Id, presidencia.Id, Inicio.AddDays(2), Inicio.AddDays(fim), MotivoDoAfastamento, null);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente,
            ComposicaoDaBancaErrorCodes.PeriodoDaSubstituicaoInvalido);
        composicao.Substituicoes.Should().ContainSingle();
    }

    [Fact]
    public void Operacoes_AlvoAusente_Recusam()
    {
        ComposicaoDaBanca composicao = new(_banca, [], []);
        composicao.Revogar(Guid.NewGuid(), Autora, Inicio).IsFailure.Should().BeTrue();
        composicao.AnteciparFimDaSubstituicao(Guid.NewGuid(), Inicio).IsFailure.Should().BeTrue();
    }
    [Fact]
    public void RegistrarSubstituicao_PapelCoberturaESobreposicoesInvalidos_AcumulaNaOrdem()
    {
        DesignacaoNaBanca presidencia = Designacao(FuncaoNaBanca.Presidencia, 3);
        DesignacaoNaBanca integrante = Designacao(FuncaoNaBanca.Integrante);
        SubstituicaoNaBanca anterior = Substituicao(presidencia.Id, integrante.Id, 1, 5);
        ComposicaoDaBanca composicao = new(_banca, [presidencia, integrante], [anterior]);
        Result<PeriodoDaSubstituicao> resultado = composicao.ConferirSubstituicao(presidencia.Id, integrante.Id, Inicio.AddDays(2), Inicio.AddDays(6), MotivoDoAfastamento, null);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice,
            ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia, ComposicaoDaBancaErrorCodes.PeriodoSobreposto,
            ComposicaoDaBancaErrorCodes.PeriodoSobreposto);
        composicao.Substituicoes.Should().ContainSingle();
    }

}
