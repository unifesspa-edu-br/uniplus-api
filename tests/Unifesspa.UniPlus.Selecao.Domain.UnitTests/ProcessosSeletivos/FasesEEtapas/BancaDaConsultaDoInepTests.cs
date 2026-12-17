namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.HomologacaoDasInscricoes.CondicoesDeHomologacaoParaTestes;

public sealed class BancaDaConsultaDoInepTests
{
    private const string Codigo = "ProcessoSeletivo.BancaDaConsultaDoInepAmbigua";
    private static readonly EtapasDoProcesso SemEtapas = Etapas();
    private static BancaRequerida Banca(string chave) => BancaRequerida.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), [], BancasDeTeste.Regra());
    private static BancaDaEtapa BancaNaEtapa(string chave) => BancaDaEtapa.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), BancasDeTeste.Regra());
    private static ProdutoDaFase Produto(string? responsavel = null, params string[] publicadoras)
    {
        ProdutoDaFase produto = ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Definitivo, responsavel);
        produto.DefinirBancasQuePublicam([.. publicadoras.Select(static chave => ChaveLocal.Criar(chave).Value)]);
        return produto;
    }
    private static ModeloDeFase Fase(BancaRequerida[] bancas, ProdutoDaFase produto, bool confirma = true, int ordem = 1) =>
        new ModeloDeFase("HOMOLOGACAO", ordem).Homologando(RegraDeHomologacaoDasInscricoes.Declarar("RESULTADO",
            confirma ? [Alternativa(ConfirmacaoDoInep(2026, "SEM_RESULTADO_INEP"))] : [])) with
        { Bancas = bancas, Produtos = [produto] };
    private static string[] Causas(CronogramaDoProcesso cronograma, EtapasDoProcesso? etapas = null) =>
        [.. BancaDaConsultaDoInep.Conferir(OrigemCandidatos.InscricaoPropria, cronograma, etapas ?? SemEtapas).Causas.Select(static causa => causa.Error.Code)];

    [Theory]
    [InlineData(null)]
    [InlineData("outra")]
    public void UmaBanca_ComOuSemIndicacao_NaoRecusa(string? indicacao) =>
        Causas(Fases(Fase([Banca("primeira")], Produto(indicacao)))).Should().BeEmpty();

    [Fact]
    public void DuasBancas_SemIndicacao_Recusa() =>
        Causas(Fases(Fase([Banca("primeira"), Banca("segunda")], Produto()))).Should().Equal(Codigo);

    [Fact]
    public void DuasBancas_UmaIndicada_NaoRecusa() =>
        Causas(Fases(Fase([Banca("primeira"), Banca("segunda")], Produto("primeira")))).Should().BeEmpty();

    [Fact]
    public void DuasBancas_AmbasIndicadas_Recusa() =>
        Causas(Fases(Fase([Banca("primeira"), Banca("segunda")], Produto("primeira", "segunda")))).Should().Equal(Codigo);

    [Fact]
    public void DuasBancas_IndicadaUmaEOutraFora_NaoRecusa() =>
        Causas(Fases(Fase([Banca("primeira"), Banca("segunda")], Produto("primeira", "outra")))).Should().BeEmpty();

    [Fact]
    public void DuasBancas_SemConfirmacaoDoInep_NaoRecusa() =>
        Causas(Fases(Fase([Banca("primeira"), Banca("segunda")], Produto(), false))).Should().BeEmpty();

    [Fact]
    public void BancasNaFaseENaEtapa_IndicadaADaFase_NaoRecusa()
    {
        BancaDaEtapa bancaDaEtapa = BancaDaEtapa.Criar(ChaveLocal.Criar("segunda").Value,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), BancasDeTeste.Regra());
        EtapasDoProcesso etapas = Etapas(EtapaNaFase("HOMOLOGACAO") with { Bancas = [bancaDaEtapa] });
        Causas(Fases(Fase([Banca("primeira")], Produto("primeira"))), etapas).Should().BeEmpty();
    }

    [Fact]
    public void DuasBancasSoNaEtapa_SemIndicacao_NaoRecusa()
    {
        EtapasDoProcesso etapas = Etapas(EtapaNaFase("HOMOLOGACAO") with { Bancas = [BancaNaEtapa("primeira"), BancaNaEtapa("segunda")] });
        Causas(Fases(Fase([], Produto())), etapas).Should().BeEmpty();
        BancaDaConsultaDoInep.Resolver(Fase([], Produto()).Declarar(), etapas).Situacao.Should().Be(BancaDaConsultaDoInep.SituacaoDaBanca.SoNasEtapas);
    }

    [Fact]
    public void UmaBancaSoNaEtapa_Resolver_RetornaResolvida()
    {
        EtapasDoProcesso etapas = Etapas(EtapaNaFase("HOMOLOGACAO") with { Bancas = [BancaNaEtapa("primeira")] });
        BancaDaConsultaDoInep.ResultadoDaBanca resultado = BancaDaConsultaDoInep.Resolver(Fase([], Produto()).Declarar(), etapas);
        resultado.Situacao.Should().Be(BancaDaConsultaDoInep.SituacaoDaBanca.Resolvida);
        resultado.Chave.Should().Be(ChaveLocal.Criar("primeira").Value);
    }

    [Fact]
    public void BancasNaFaseENaEtapa_SemIndicacao_Recusa()
    {
        EtapasDoProcesso etapas = Etapas(EtapaNaFase("HOMOLOGACAO") with { Bancas = [BancaNaEtapa("segunda")] });
        Causas(Fases(Fase([Banca("primeira")], Produto())), etapas).Should().Equal(Codigo);
    }

    [Fact]
    public void BancasDaEtapaRecusadas_FicaSemJulgar()
    {
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([EtapaNaFase("HOMOLOGACAO").Adotada()], ComPartesRecusadas("etapas[0].bancas"));
        Veredicto veredicto = BancaDaConsultaDoInep.Conferir(OrigemCandidatos.InscricaoPropria,
            Fases(Fase([Banca("primeira"), Banca("segunda")], Produto())), etapas);
        veredicto.Causas.Should().BeEmpty();
        veredicto.Indeterminado.Should().BeTrue();
    }

    [Fact]
    public void NenhumaBanca_RetornaSemBanca() =>
        BancaDaConsultaDoInep.Resolver(Fase([], Produto()).Declarar(), SemEtapas).Situacao.Should().Be(BancaDaConsultaDoInep.SituacaoDaBanca.SemBanca);

    [Theory]
    [InlineData("fases[0].regraDeHomologacao")]
    [InlineData("fases[0].produtos")]
    [InlineData("fases[0].bancasRequeridas")]
    public void ParteRecusada_FicaSemJulgar(string caminho)
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([Fase([Banca("primeira"), Banca("segunda")], Produto()).Adotada()], ComPartesRecusadas(caminho));
        Veredicto veredicto = BancaDaConsultaDoInep.Conferir(OrigemCandidatos.InscricaoPropria, cronograma, SemEtapas);
        veredicto.Causas.Should().BeEmpty();
        veredicto.Indeterminado.Should().BeTrue();
    }

    [Fact]
    public void DuasFases_SomenteAmbigua_Recusada()
    {
        Veredicto veredicto = BancaDaConsultaDoInep.Conferir(OrigemCandidatos.InscricaoPropria,
            Fases(Fase([Banca("primeira")], Produto()), Fase([Banca("segunda"), Banca("terceira")], Produto(), ordem: 2)), SemEtapas);
        veredicto.Causas.Should().ContainSingle().Which.Field.Should().Be("fases[1].produtos");
    }
    [Fact]
    public void Causas_ComFaltaAmbiguidadeEImportacao_AcumulamNaOrdem()
    {
        CronogramaDoProcesso cronograma = Fases(Fase([], Produto()), Fase([Banca("primeira"), Banca("segunda")], Produto(), ordem: 2));
        IReadOnlyList<Unifesspa.UniPlus.Kernel.Results.FieldError> causas = ExigenciaDasBancasDaHomologacao.Causas(OrigemCandidatos.ImportacaoExterna, cronograma, SemEtapas);
        causas.Select(static causa => causa.Error.Code).Should().Equal(
            "ProcessoSeletivo.HomologacaoDasInscricoesSemBanca", Codigo,
            "ProcessoSeletivo.ImportacaoExternaSemBancaDeImportacaoDeCandidatos");
    }

    [Theory]
    [InlineData(2026, true)]
    [InlineData(2025, false)]
    public void ExigeConsultaAoInepNaEdicao_SoNaEdicaoDaRegra(int edicao, bool esperado) =>
        BancaDaConsultaDoInep.ExigeConsultaAoInepNaEdicao(Fase([Banca("primeira")], Produto()).Declarar(), edicao).Should().Be(esperado);

    [Fact]
    public void ExigeConsultaAoInepNaEdicao_FaseSemConfirmacaoDoInep_NaoExige() =>
        BancaDaConsultaDoInep.ExigeConsultaAoInepNaEdicao(Fase([Banca("primeira")], Produto(), false).Declarar(), 2026).Should().BeFalse();
}
