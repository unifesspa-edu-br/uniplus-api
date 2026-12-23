namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConclusaoNoCursoTests
{
    private static readonly ConclusaoNoCurso SemNada = new()
    {
        Eliminada = false,
        TemVagaNoCurso = false,
        EmDisputaPelaUltimaVaga = false,
        EsperaVaga = false,
        TemVagaEmOutroCurso = false,
        CalculoConcluido = true,
    };

    private static readonly ConclusaoNoCurso Tudo = new()
    {
        Eliminada = true,
        TemVagaNoCurso = true,
        EmDisputaPelaUltimaVaga = true,
        EsperaVaga = true,
        TemVagaEmOutroCurso = true,
        CalculoConcluido = false,
    };

    [Fact(DisplayName = "Cada dado registrado, sozinho, dá a situação dele")]
    public void Situacao_UmDadoSo_SituacaoDele()
    {
        (SemNada with { Eliminada = true }).Situacao.Should().Be(SituacaoNoCurso.Eliminada);
        (SemNada with { TemVagaNoCurso = true }).Situacao.Should().Be(SituacaoNoCurso.Classificada);
        (SemNada with { EmDisputaPelaUltimaVaga = true }).Situacao.Should().Be(SituacaoNoCurso.EmDisputa);
        (SemNada with { EsperaVaga = true }).Situacao.Should().Be(SituacaoNoCurso.ListaDeEspera);
        (SemNada with { TemVagaEmOutroCurso = true }).Situacao.Should().Be(SituacaoNoCurso.ClassificadaEmOutroCurso);
        (SemNada with { CalculoConcluido = false }).Situacao.Should().Be(SituacaoNoCurso.ResultadoNaoDefinido);
        SemNada.Situacao.Should().Be(SituacaoNoCurso.NaoClassificada);
    }

    [Fact(DisplayName = "Com todos os dados juntos, retirar um de cada vez dá as situações na ordem em que se aplicam")]
    public void Situacao_DadosJuntos_NaOrdemDePrecedencia()
    {
        ConclusaoNoCurso semEliminacao = Tudo with { Eliminada = false };
        ConclusaoNoCurso semVaga = semEliminacao with { TemVagaNoCurso = false };
        ConclusaoNoCurso semDisputa = semVaga with { EmDisputaPelaUltimaVaga = false };
        ConclusaoNoCurso semEspera = semDisputa with { EsperaVaga = false };
        ConclusaoNoCurso semVagaEmOutro = semEspera with { TemVagaEmOutroCurso = false };
        ConclusaoNoCurso concluido = semVagaEmOutro with { CalculoConcluido = true };

        new[] { Tudo, semEliminacao, semVaga, semDisputa, semEspera, semVagaEmOutro, concluido }.Select(static conclusao => conclusao.Situacao)
            .Should().Equal(Enum.GetValues<SituacaoNoCurso>());
    }

    [Fact(DisplayName = "No cálculo que parou por empate, ninguém fica como não classificado")]
    public void Situacao_CalculoInterrompido_NuncaNaoClassificada()
    {
        IEnumerable<ConclusaoNoCurso> todas = Enumerable.Range(0, 32).Select(static combinacao => new ConclusaoNoCurso
        {
            Eliminada = (combinacao & 1) != 0,
            TemVagaNoCurso = (combinacao & 2) != 0,
            EmDisputaPelaUltimaVaga = (combinacao & 4) != 0,
            EsperaVaga = (combinacao & 8) != 0,
            TemVagaEmOutroCurso = (combinacao & 16) != 0,
            CalculoConcluido = false,
        });

        todas.Select(static conclusao => conclusao.Situacao).Should().NotContain(SituacaoNoCurso.NaoClassificada);
    }

    [Fact(DisplayName = "A representação em texto não diz a situação da pessoa")]
    public void ToString_SemASituacao() => Tudo.ToString().Should().Be(nameof(ConclusaoNoCurso));
}
