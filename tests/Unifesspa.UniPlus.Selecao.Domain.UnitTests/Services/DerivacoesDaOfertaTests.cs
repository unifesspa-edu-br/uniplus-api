namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A modalidade do candidato e a opção pelas cotas da lei saem das modalidades ofertadas (ADR-0144):
/// a modalidade é a união das regras congeladas, e a opção só existe com cota da lei ofertada.
/// </summary>
public sealed class DerivacoesDaOfertaTests
{
    private static readonly (string, bool) Optou = (OpcaoPelasCotasDaLei.Dado, true);
    private static readonly (string, bool) NaoOptou = (OpcaoPelasCotasDaLei.Dado, false);

    private static DadoResolvido Sim => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(true));

    private static DadoResolvido Nao => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false));

    [Fact(DisplayName = "Sem modalidade ofertada, a oferta não deriva nada")]
    public void SemOferta_NaoDeriva() =>
        DerivacoesDaOferta.Efetivas([], Array.Empty<ModalidadeSelecionada>()).Should().BeEmpty();

    [Fact(DisplayName = "Com cota da lei ofertada, a opção pelas cotas é derivada da escola pública e da opção pelas vagas de escola pública")]
    public void ComCota_DerivaAOpcao()
    {
        IReadOnlyList<ConfiguracaoDerivacaoDado> efetivas = DerivacoesDaOferta.Efetivas([], [Oferta(
            Modalidade("AC", NaturezaLegalModalidade.Ampla),
            Modalidade("LI_EP", NaturezaLegalModalidade.CotaReservada, [Optou]))]);

        ConfiguracaoDerivacaoDado opcao = efetivas.Should().ContainSingle(d => d.CodigoDado == OpcaoPelasCotasDaLei.Dado).Which;
        opcao.Booleano.Should().BeTrue();
        opcao.DadosCitados.Should().BeEquivalentTo(OpcaoPelasCotasDaLei.DependenciasDaOpcao);
    }

    [Fact(DisplayName = "Com cota da lei ofertada e sem o egresso configurado, o egresso vem pela regra do sistema")]
    public void ComCota_SemEgressoConfigurado_UsaARegraDoSistema()
    {
        IReadOnlyList<ConfiguracaoDerivacaoDado> efetivas = DerivacoesDaOferta.Efetivas([], [Oferta(
            Modalidade("AC", NaturezaLegalModalidade.Ampla),
            Modalidade("LI_EP", NaturezaLegalModalidade.CotaReservada, [Optou]))]);

        ConfiguracaoDerivacaoDado egresso = efetivas.Should().ContainSingle(d => d.CodigoDado == OrigemEscolar.DadoEgresso).Which;
        egresso.Booleano.Should().BeTrue();
        egresso.DadosCitados.Should().BeEquivalentTo(OrigemEscolar.DependenciasDoEgresso);
    }

    [Fact(DisplayName = "O egresso que o processo configura prevalece sobre a regra do sistema")]
    public void EgressoConfigurado_Prevalece()
    {
        ConfiguracaoDerivacaoDado configurado = ConfiguracaoDerivacaoDado.Criar(
            OrigemEscolar.DadoEgresso, [RegraDerivacaoConfigurada.Criar(0, null, null).Value!]).Value!;

        IReadOnlyList<ConfiguracaoDerivacaoDado> efetivas = DerivacoesDaOferta.Efetivas([configurado], [Oferta(
            Modalidade("AC", NaturezaLegalModalidade.Ampla),
            Modalidade("LI_EP", NaturezaLegalModalidade.CotaReservada, [Optou]))]);

        efetivas.Should().ContainSingle(d => d.CodigoDado == OrigemEscolar.DadoEgresso).Which.Should().BeSameAs(configurado);
    }

    [Fact(DisplayName = "Sem cota da lei ofertada, o egresso não vem pela regra do sistema")]
    public void SemCota_NaoSupreOEgresso() =>
        DerivacoesDaOferta.Efetivas([], [Oferta(
                Modalidade("AC", NaturezaLegalModalidade.Ampla),
                Modalidade("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, [("PCD", true)]))])
            .Should().NotContain(d => d.CodigoDado == OrigemEscolar.DadoEgresso);

    [Fact(DisplayName = "A modalidade do candidato é a união das regras das modalidades ofertadas, uma por código")]
    public void Modalidade_UneAsRegrasOfertadas()
    {
        ModalidadeSelecionada pcd = Modalidade("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, [("PCD", true)]);
        IReadOnlyList<ConfiguracaoDerivacaoDado> efetivas = DerivacoesDaOferta.Efetivas([], [
            Oferta(Modalidade("AC", NaturezaLegalModalidade.Ampla), pcd, Modalidade("LI_PCD", NaturezaLegalModalidade.CotaReservada, [Optou, ("PCD", true)])),
            Oferta(Modalidade("AC", NaturezaLegalModalidade.Ampla), pcd, Modalidade("LI_PCD", NaturezaLegalModalidade.CotaReservada, [Optou, ("PCD", true)])),
        ]);

        string[] modalidades = Derivar(efetivas, (OpcaoPelasCotasDaLei.Dado, Nao), ("PCD", Sim));

        modalidades.Should().Equal("AC", "AC_PCD");
        efetivas.Single(d => d.CodigoDado == ModalidadeDoCandidato.Dado).Regras.Should().HaveCount(3, "a modalidade em duas ofertas tem uma regra só");
    }

    [Fact(DisplayName = "Com cota da lei ofertada, quem optou pelas cotas e tem deficiência também concorre à AC_PCD")]
    public void ComCota_QuemOptouPelasCotasConcorreTambemAAcPcd()
    {
        IReadOnlyList<ConfiguracaoDerivacaoDado> efetivas = DerivacoesDaOferta.Efetivas([], [Oferta(
            Modalidade("AC", NaturezaLegalModalidade.Ampla),
            Modalidade("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, [("PCD", true)]),
            Modalidade("LI_PCD", NaturezaLegalModalidade.CotaReservada, [Optou, ("PCD", true)]))]);

        Derivar(efetivas, (OpcaoPelasCotasDaLei.Dado, Sim), ("PCD", Sim)).Should().Equal("AC", "AC_PCD", "LI_PCD");
    }

    [Fact(DisplayName = "Sem cota da lei ofertada, a oferta só com AC e AC_PCD cita só os dados de deficiência e não deriva a opção pelas cotas")]
    public void SoAcEAcPcd_CitaSoOsDadosDeDeficiencia()
    {
        IReadOnlyList<ConfiguracaoDerivacaoDado> efetivas = DerivacoesDaOferta.Efetivas([], [Oferta(
            Modalidade("AC", NaturezaLegalModalidade.Ampla),
            Modalidade("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, [("PCD", true), ("CONCORRER_PCD", true)]))]);

        efetivas.Select(static d => d.CodigoDado).Should().Equal(ModalidadeDoCandidato.Dado);
        efetivas.Single().DadosCitados.Should().BeEquivalentTo(["PCD", "CONCORRER_PCD"]);
    }

    [Fact(DisplayName = "Sem cota da lei ofertada, a opção pelas cotas vale falso: não é derivada e sai das regras")]
    public void SemCota_OpcaoValeFalso()
    {
        IReadOnlyList<ConfiguracaoDerivacaoDado> efetivas = DerivacoesDaOferta.Efetivas([], [Oferta(
            Modalidade("AC", NaturezaLegalModalidade.Ampla),
            Modalidade("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, [("PCD", true), ("CONCORRER_PCD", true)]),
            Modalidade("ESPECIAL", NaturezaLegalModalidade.AcaoAfirmativa, [Optou, ("PCD", true)]))]);

        efetivas.Should().NotContain(d => d.CodigoDado == OpcaoPelasCotasDaLei.Dado);
        ConfiguracaoDerivacaoDado modalidade = efetivas.Single(d => d.CodigoDado == ModalidadeDoCandidato.Dado);
        modalidade.DadosCitados.Should().BeEquivalentTo(["PCD", "CONCORRER_PCD"]);
        modalidade.Regras.Select(static r => r.Contribui).Should().Equal(["AC", "AC_PCD"],
            "a modalidade que só vale para quem optou não tem candidato sem cota da lei ofertada");
        Derivar(efetivas, ("PCD", Sim), ("CONCORRER_PCD", Sim)).Should().Equal("AC", "AC_PCD");
    }

    [Fact(DisplayName = "Sem cota da lei ofertada, a cláusula que só recusava a opção vale para todos")]
    public void SemCota_ClausulaSoComARecusaVale() =>
        Derivar(
                DerivacoesDaOferta.Efetivas([], [Oferta(
                    Modalidade("AC", NaturezaLegalModalidade.Ampla),
                    Modalidade("AC_X", NaturezaLegalModalidade.AcaoAfirmativa, [NaoOptou]))]))
            .Should().Equal("AC", "AC_X");

    [Fact(DisplayName = "As derivações que o processo configura continuam entre as efetivas")]
    public void Configuradas_Continuam()
    {
        ConfiguracaoDerivacaoDado configurada = ConfiguracaoDerivacaoDado.Criar(
            "PRETO_DECLARADO", [RegraDerivacaoConfigurada.Criar(0, null, null).Value!]).Value!;

        DerivacoesDaOferta.Efetivas([configurada], [Oferta(Modalidade("AC", NaturezaLegalModalidade.Ampla))])
            .Select(static d => d.CodigoDado).Should().Equal("PRETO_DECLARADO", ModalidadeDoCandidato.Dado);
    }

    [Fact(DisplayName = "A distribuição das ofertas escolhidas é a união das delas; sem escolha, ou com oferta desconhecida, são todas")]
    public void DistribuicaoDasOfertas_EscolheAsOfertasOuFicaComTodas()
    {
        ConfiguracaoDistribuicaoVagas a = Oferta(Modalidade("AC", NaturezaLegalModalidade.Ampla));
        ConfiguracaoDistribuicaoVagas b = Oferta(Modalidade("AC", NaturezaLegalModalidade.Ampla), Modalidade("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa));

        DerivacoesDaOferta.DistribuicaoDasOfertas([a, b], [b.OfertaCursoOrigemId]).Should().Equal(b);
        DerivacoesDaOferta.DistribuicaoDasOfertas([a, b], [a.OfertaCursoOrigemId, b.OfertaCursoOrigemId]).Should().Equal(a, b);
        DerivacoesDaOferta.DistribuicaoDasOfertas([a, b], []).Should().Equal(a, b);
        DerivacoesDaOferta.DistribuicaoDasOfertas([a, b], [Guid.CreateVersion7()]).Should().Equal(a, b);
        DerivacoesDaOferta.DistribuicaoDasOfertas([a], [a.OfertaCursoOrigemId]).Should().Equal(a);
    }

    private static string[] Derivar(IReadOnlyList<ConfiguracaoDerivacaoDado> efetivas, params (string Dado, DadoResolvido Valor)[] dados)
    {
        ConfiguracaoDerivacaoDado modalidade = efetivas.Single(d => d.CodigoDado == ModalidadeDoCandidato.Dado);
        string[] codigos = [.. modalidade.Regras.Select(static r => r.Contribui!)];
        ResultadoDerivacao resultado = CalculoDosDadosDerivados.Derivar(
            modalidade.ParaDerivacaoDoDado(codigos).Value!,
            dados.ToDictionary(static f => f.Dado, static f => f.Valor, StringComparer.Ordinal));
        resultado.Estado.Should().Be(EstadoDado.Resolvido);
        return [.. resultado.Valores.Order(StringComparer.Ordinal)];
    }

    private static ConfiguracaoDistribuicaoVagas Oferta(params ModalidadeSelecionada[] modalidades) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 10 * modalidades.Length, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)), Modalidades = modalidades },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static ModalidadeSelecionada Modalidade(
        string codigo, NaturezaLegalModalidade natureza, IReadOnlyList<(string Dado, bool Valor)>? atomos = null) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, natureza, ComposicaoVagasModalidade.SuplementarAoTotal) with
        {
            RegraRemanejamento = natureza == NaturezaLegalModalidade.CotaReservada ? RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento : null,
            RegraDeAplicabilidade = atomos is null
                ? PredicadoDnf.SemClausula
                : PredicadoDnf.CriarDeCondicoesAgrupadas([.. atomos.Select(static a => (0, CondicaoDnf.Criar(
                    a.Dado, Operador.Igual, JsonSerializer.SerializeToElement(a.Valor)).Value!))]).Value!,
            BaseLegal = "base legal"
        }, 10).Value!;
}
