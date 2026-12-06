namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.VagasDoDocumentoDeTeste;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

internal static class ApoioDasRecusasDeVagas
{
    internal static ConfiguracaoDistribuicaoVagas[] Ofertas(ModalidadeSelecionada[] primeira, ModalidadeSelecionada[] segunda) =>
        [Oferta(primeira, OfertaCursoDeTeste.Pedagogia), Oferta(segunda, OfertaCursoDeTeste.Medicina)];

    internal static ConfiguracaoDeclarada Configuracao(ConfiguracaoDistribuicaoVagas[] ofertas)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        VagasDeclaradas vagas = new(ofertas, original.Vagas.OpcoesDeCurso, original.Vagas.AplicaFada,
            original.Vagas.Fada, original.Vagas.Cascata, original.Vagas.AtendimentoEspecializado);
        return new(original.Identidade, original.Cronograma, original.Avaliacao, vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
    }

    internal static bool Painel(ConfiguracaoDeclarada configuracao, string codigo) =>
        ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Para(ProcessoConformeFactory.Criar()))
            .Single(item => item.Codigo == codigo).Ok;

    internal static ModalidadeSelecionada SemRemanejamento(string codigo) => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal)
            with
        { BaseLegal = "base legal" }, 10).Value!;
}

public sealed class RecusasDaRegraIncoerenteComANaturezaTests
{
    [Fact]
    public void ModalidadesRepetidasEmCursos_DevolveUmaRecusaPorCodigoNaPrimeiraOcorrencia()
    {
        ModalidadeSelecionada cotaZ = CotaDaLei("Z", PredicadoDnf.SemClausula);
        ModalidadeSelecionada cotaA = CotaDaLei("A", PredicadoDnf.SemClausula);
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas([Ampla(), cotaZ, cotaA], [Ampla(), cotaZ]));
        IReadOnlyList<FieldError> recusas = RegrasDasModalidadesNasOfertas.RegraIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas);
        recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("distribuicaoVagas[0].modalidadeIds[1]", ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza),
            ("distribuicaoVagas[0].modalidadeIds[2]", ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza));
        ApoioDasRecusasDeVagas.Painel(configuracao, "modalidade_regra_incoerente_com_a_natureza").Should().Be(recusas.Count == 0);
    }
}

public sealed class RecusasDoRemanejamentoIncoerenteComANaturezaTests
{
    [Fact]
    public void ModalidadesRepetidasEmCursos_DevolveUmaRecusaPorCodigoNaPrimeiraOcorrencia()
    {
        ModalidadeSelecionada acaoZ = ApoioDasRecusasDeVagas.SemRemanejamento("Z");
        ModalidadeSelecionada acaoA = ApoioDasRecusasDeVagas.SemRemanejamento("A");
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas([Ampla(), acaoZ, acaoA], [Ampla(), acaoZ]));
        IReadOnlyList<FieldError> recusas = RegrasDasModalidadesNasOfertas.RemanejamentoIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas);
        recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("distribuicaoVagas[0].modalidadeIds[1]", ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza),
            ("distribuicaoVagas[0].modalidadeIds[2]", ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza));
        ApoioDasRecusasDeVagas.Painel(configuracao, "modalidade_remanejamento_incoerente_com_a_natureza").Should().Be(recusas.Count == 0);
    }
}

public sealed class RecusasDaAplicabilidadeDivergenteEntreOfertasTests
{
    [Fact]
    public void DuasModalidadesDivergentes_DevolveRecusasNaOrdemDasOcorrenciasComDefeito()
    {
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas(
            [Ampla(), AcaoAfirmativa("Z", PredicadoDnf.SemClausula), AcaoAfirmativa("A", PredicadoDnf.SemClausula)],
            [Ampla(), AcaoAfirmativa("A", ExigeTodos("DADO")), AcaoAfirmativa("Z", ExigeTodos("DADO"))]));
        IReadOnlyList<FieldError> recusas = RegrasDasModalidadesNasOfertas.RegraDeAplicabilidadeDivergenteEntreOfertas(configuracao.Vagas.DistribuicaoVagas);
        recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("distribuicaoVagas[1].modalidadeIds[1]", ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente),
            ("distribuicaoVagas[1].modalidadeIds[2]", ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente));
        ApoioDasRecusasDeVagas.Painel(configuracao, "modalidade_regra_de_aplicabilidade_divergente").Should().Be(recusas.Count == 0);
    }
    [Fact]
    public void MesmaDivergenciaEmDoisCursos_DevolveUmaRecusaNaPrimeiraOcorrenciaComDefeito()
    {
        ModalidadeSelecionada original = AcaoAfirmativa("X", PredicadoDnf.SemClausula);
        ModalidadeSelecionada divergente = AcaoAfirmativa("X", ExigeTodos("DADO"));
        ConfiguracaoDistribuicaoVagas[] ofertas = [Oferta([Ampla(), original], OfertaCursoDeTeste.Pedagogia),
            Oferta([Ampla(), divergente], OfertaCursoDeTeste.Medicina), Oferta([Ampla(), divergente], OfertaCursoDeTeste.Pedagogia)];
        RegrasDasModalidadesNasOfertas.RegraDeAplicabilidadeDivergenteEntreOfertas(ofertas)
            .Select(r => (r.Field, r.Error.Code)).Should().Equal(
                ("distribuicaoVagas[1].modalidadeIds[1]", ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente));
    }

}

public sealed class RecusasDaExclusividadeEntreCotaEAcaoAfirmativaTests
{
    [Fact]
    public void DoisParesPossiveis_DevolveNaOrdemDoDocumento()
    {
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas(
            [Ampla(), CotaDaLei("Z", Exige((OpcaoPelasCotasDaLei.Dado, true))), CotaDaLei("A", Exige((OpcaoPelasCotasDaLei.Dado, true))), AcaoAfirmativa("X", PredicadoDnf.SemClausula)],
            [Ampla(), AcaoAfirmativa("X", PredicadoDnf.SemClausula)]));
        IReadOnlyList<FieldError> recusas = ExclusividadeEntreCotaEAcaoAfirmativa.PendenciaDaExclusividadeEntreCotaEAcaoAfirmativa(configuracao);
        recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("distribuicaoVagas[0].modalidadeIds[3]", ProcessoSeletivoErrorCodes.CotaEAcaoAfirmativaDerivaveisJuntas),
            ("distribuicaoVagas[0].modalidadeIds[3]", ProcessoSeletivoErrorCodes.CotaEAcaoAfirmativaDerivaveisJuntas));
        recusas[0].Error.Message.Should().Contain("cota Z —");
        recusas[1].Error.Message.Should().Contain("cota A —");
        ApoioDasRecusasDeVagas.Painel(configuracao, "derivacao_cota_e_acao_afirmativa_juntas").Should().Be(recusas.Count == 0);
    }
}

public sealed class ConformidadeDasRecusasDeVagasTests
{
    [Fact]
    public void DistribuicaoSemProblemas_ListasVaziasEPainelVerde()
    {
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas([Ampla()], [Ampla()]));
        RegrasDasModalidadesNasOfertas.RegraIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas).Should().BeEmpty();
        RegrasDasModalidadesNasOfertas.RemanejamentoIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas).Should().BeEmpty();
        RegrasDasModalidadesNasOfertas.RegraDeAplicabilidadeDivergenteEntreOfertas(configuracao.Vagas.DistribuicaoVagas).Should().BeEmpty();
        ExclusividadeEntreCotaEAcaoAfirmativa.PendenciaDaExclusividadeEntreCotaEAcaoAfirmativa(configuracao).Should().BeEmpty();
        ApoioDasRecusasDeVagas.Painel(configuracao, "modalidade_regra_incoerente_com_a_natureza").Should().BeTrue();
        ApoioDasRecusasDeVagas.Painel(configuracao, "modalidade_remanejamento_incoerente_com_a_natureza").Should().BeTrue();
        ApoioDasRecusasDeVagas.Painel(configuracao, "modalidade_regra_de_aplicabilidade_divergente").Should().BeTrue();
        ApoioDasRecusasDeVagas.Painel(configuracao, "derivacao_cota_e_acao_afirmativa_juntas").Should().BeTrue();
    }
}

public sealed class PonteirosDasRecusasDeVagasTests
{
    [Fact]
    public void OfertasEModalidadesComPosicoesDiferentes_ApontaPosicaoEnviada()
    {
        DistribuicaoNoDocumento enviada = Distribuicao(3) with { Modalidades = [new(2, "AC", 6), new(7, "AC_PCD", 4)] };
        DistribuicoesLidas lidas = LeituraDasDistribuicoesDeVagas.Ler([Distribuicao(0, TextoDigitado), enviada], Cadastros());
        ConfiguracaoDistribuicaoVagas[] ofertas = [.. lidas.Adotadas.Select(static item => item.Distribuicao!)];
        PonteiroNoDocumento.Converter(RegrasDasModalidadesNasOfertas.RemanejamentoIncoerenteComANatureza(ofertas), lidas.Origem())
            .Select(r => (r.Field, r.Error.Code)).Should().Equal(
                ("/distribuicaoVagas/3/modalidades/7/codigo", ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza));
    }
}
