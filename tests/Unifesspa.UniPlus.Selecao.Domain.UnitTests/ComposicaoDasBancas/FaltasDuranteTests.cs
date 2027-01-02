namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class FaltasDuranteTests
{
    private static readonly ComposicaoDeclarada Declarada = new(2, 2, 1, true, false);
    private readonly BancaDeTeste _banca = new();

    [Fact]
    public void FaltasDurante_ComposicaoCompleta_NaoRetornaFaltas()
    {
        _banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        _banca.Titular("integrante");
        Faltas().Should().BeEmpty();
    }

    [Fact]
    public void FaltasDurante_SemIntegrantes_RetornaIntervaloInteiro() =>
        Faltas().Should().Equal(Trecho(10, 20, 2, true));

    [Fact]
    public void FaltasDurante_FaltasDiferentes_RetornaCadaTrecho()
    {
        _banca.Titular("integrante", de: 15);
        Faltas().Should().Equal(Trecho(10, 15, 2, true), Trecho(15, 20, 1, true));
    }

    [Fact]
    public void FaltasDurante_FaltaSomenteNoMeio_RetornaIntervaloDaFalta()
    {
        _banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        _banca.Titular("anterior", ate: 13);
        _banca.Titular("sucessora", de: 17);
        Faltas().Should().Equal(Trecho(13, 17, 1, false));
    }

    [Fact]
    public void FaltasDurante_SucessoraComecaNoFimDaAnterior_MantemCobertura()
    {
        _banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        _banca.Titular("anterior", ate: 15);
        _banca.Titular("sucessora", de: 15);
        Faltas().Should().BeEmpty();
    }

    [Fact]
    public void FaltasDurante_DesignacaoTerminaNoFim_MantemCobertura()
    {
        _banca.Titular("presidencia", FuncaoNaBanca.Presidencia, ate: 20);
        _banca.Titular("integrante");
        Faltas().Should().BeEmpty();
    }

    [Fact]
    public void FaltasDurante_SuplenteCobreParte_RetornaSomenteTrechoSemCobertura()
    {
        _banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca titular = _banca.Titular("titular");
        PessoaDaBanca autora = new("emissor", "autora");
        DesignacaoNaBanca suplente = DesignacaoNaBanca.Criar(_banca.Id, new("emissor", "suplente"),
            TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, BancaDeTeste.Dia(0), BancaDeTeste.Dia(15));
        suplente.Designar(Guid.NewGuid(), Guid.NewGuid(), autora, BancaDeTeste.Dia(0));
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(_banca.Id, titular.Id, suplente.Id,
            PeriodoDaSubstituicao.Criar(BancaDeTeste.Dia(12), BancaDeTeste.Dia(18)), autora,
            TextoSensivelCifrado.Reidratar([1]), BancaDeTeste.Dia(12));
        ComposicaoDaBanca composicao = new(_banca.Id, [.. _banca.Composicao.Designacoes, suplente], [substituicao]);
        composicao.FaltasDurante(Declarada, BancaDeTeste.Dia(10), BancaDeTeste.Dia(20))
            .Should().Equal(Trecho(15, 18, 1, false));
    }

    [Fact]
    public void FaltasDurante_MesmaFaltaEmLimitesSeguidos_ReuneTrechos()
    {
        _banca.Titular("anterior", ate: 15);
        _banca.Titular("sucessora", de: 15);
        Faltas().Should().Equal(Trecho(10, 20, 1, true));
    }

    private IReadOnlyList<TrechoComFaltaNaBanca> Faltas() =>
        _banca.Composicao.FaltasDurante(Declarada, BancaDeTeste.Dia(10), BancaDeTeste.Dia(20));

    private static TrechoComFaltaNaBanca Trecho(int inicio, int fim, int titulares, bool presidencia) =>
        new(BancaDeTeste.Dia(inicio), BancaDeTeste.Dia(fim), new(titulares, presidencia));
}
