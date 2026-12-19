namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;

public sealed class BancaDaConsultaDoInepTests
{
    private static BancaRequerida Banca(string chave) => BancaRequerida.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), [], BancasDeTeste.Regra());
    private static BancaDaEtapa BancaNaEtapa(string chave) => BancaDaEtapa.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), BancasDeTeste.Regra());
    private static CronogramaDoProcesso Cronograma(params BancaRequerida[] bancas) => Fases(new ModeloDeFase("NOTA", 1) { Bancas = bancas });
    private static EtapasDoProcesso Etapa(params BancaDaEtapa[] bancas) => Etapas(EtapaNaFase("NOTA") with { NotaDoEnem = true, Bancas = bancas });
    private static Veredicto Conferir(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        BancaDaConsultaDoInep.Conferir(cronograma, etapas);

    [Fact]
    public void Resolver_BancaNaEtapa_RetornaBancaDaEtapa()
    {
        BancaDaConsultaDoInep.ResultadoDaBanca resultado = BancaDaConsultaDoInep.Resolver(Etapa(BancaNaEtapa("a")).Etapas[0], Cronograma().Fases[0]);
        resultado.Situacao.Should().Be(BancaDaConsultaDoInep.SituacaoDaBanca.Resolvida);
        resultado.NaEtapa.Should().BeTrue();
    }

    [Fact]
    public void Resolver_BancaNaFase_RetornaBancaDaFase()
    {
        BancaDaConsultaDoInep.ResultadoDaBanca resultado = BancaDaConsultaDoInep.Resolver(Etapa().Etapas[0], Cronograma(Banca("a")).Fases[0]);
        resultado.Situacao.Should().Be(BancaDaConsultaDoInep.SituacaoDaBanca.Resolvida);
        resultado.NaEtapa.Should().BeFalse();
    }

    [Fact]
    public void Conferir_SemBanca_RecusaNaEtapa() =>
        Conferir(Cronograma(), Etapa()).Causas.Should().ContainSingle().Which.Field.Should().Be("etapas[0].bancas");

    [Fact]
    public void Conferir_DuasBancas_RecusaAmbiguidade()
    {
        DomainError erro = Conferir(Cronograma(Banca("a")), Etapa(BancaNaEtapa("b"))).Causas.Should().ContainSingle().Which.Error;
        erro.Code.Should().Be("ProcessoSeletivo.BancaDaConsultaDoInepAmbigua");
        erro.Message.Should().Be("Duas ou mais bancas de importação das notas do INEP servem à mesma etapa. Deixe uma.");
    }

    [Fact]
    public void Conferir_BancasRecusadas_FicaSemJulgar()
    {
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([(EtapaNaFase("NOTA") with { NotaDoEnem = true }).Adotada()], ComPartesRecusadas("etapas[0].bancas"));
        Veredicto resultado = Conferir(Cronograma(), etapas);
        resultado.Indeterminado.Should().BeTrue();
        resultado.Causas.Should().BeEmpty();
    }
    [Fact]
    public void Conferir_BancasDaFaseRecusadas_FicaSemJulgar()
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(
            [new ModeloDeFase("NOTA", 1).Adotada()], ComPartesRecusadas("fases[0].bancasRequeridas"));
        Veredicto resultado = Conferir(cronograma, Etapa());
        resultado.Indeterminado.Should().BeTrue();
        resultado.Causas.Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseAusente_FicaSemJulgar()
    {
        Veredicto resultado = Conferir(Fases(new ModeloDeFase("OUTRA", 1)), Etapa());
        resultado.Indeterminado.Should().BeTrue();
        resultado.Conforme.Should().BeFalse();
        resultado.FasesEEtapasRecusadas.Should().BeEmpty();
        resultado.Causas.Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseRecusadaEInexistente_FicaSemJulgar()
    {
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([(EtapaNaFase("NOTA") with { NotaDoEnem = true }).Adotada()], ComPartesRecusadas("etapas[0].faseCodigo"));
        Veredicto resultado = Conferir(Fases(new ModeloDeFase("OUTRA", 1)), etapas);
        resultado.Conforme.Should().BeFalse();
        resultado.FasesEEtapasRecusadas.Should().ContainSingle();
        resultado.Causas.Should().BeEmpty();
    }

    [Fact]
    public void Conferir_EtapaAnteriorRecusada_ConverteParaPosicaoDoDocumento()
    {
        OrigemNoDocumento origem = new(new Dictionary<string, IReadOnlyList<int>> { ["etapas"] = [1] }, [Recusada("etapas", 0)]);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([(EtapaNaFase("NOTA") with { NotaDoEnem = true }).Adotada()], origem);
        Veredicto resultado = Conferir(Cronograma(), etapas);
        PonteiroNoDocumento.Converter(resultado.Causas, origem).Should().ContainSingle().Which.Field.Should().Be("/etapas/1/bancas");
    }

}
