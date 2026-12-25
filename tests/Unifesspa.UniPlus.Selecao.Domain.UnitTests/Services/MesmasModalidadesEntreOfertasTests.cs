namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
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
/// Duas ofertas têm as mesmas modalidades quando os códigos, a natureza legal e a regra de aplicabilidade são os mesmos: é o
/// que decide os dados do candidato. O que só muda o quadro de vagas ou o texto não as diferencia.
/// </summary>
public sealed class MesmasModalidadesEntreOfertasTests
{
    private static readonly ModalidadeNoCadastro Ampla = ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.SuplementarAoTotal);
    private static readonly ModalidadeNoCadastro Cota = ModalidadesNoCadastroDeTeste.Da("LI_EP", NaturezaLegalModalidade.CotaReservada, ComposicaoVagasModalidade.SuplementarAoTotal);

    [Fact(DisplayName = "A ordem, a quantidade de vagas, o nome e a descrição podem ser diferentes")]
    public void OrdemQuantidadeNomeEDescricaoDiferentes_Iguais()
    {
        ConfiguracaoDistribuicaoVagas medicina = Oferta(OfertaCursoDeTeste.Medicina, (Ampla, 10), (Cota, 5));
        ConfiguracaoDistribuicaoVagas pedagogia = Oferta(OfertaCursoDeTeste.Pedagogia,
            (Cota with { Nome = "Escola pública", Descricao = "Para quem estudou em escola pública" }, 8), (Ampla with { Nome = "Vagas de ampla concorrência" }, 20));

        Iguais(medicina, pedagogia).Should().BeTrue();
    }

    [Fact(DisplayName = "A mesma regra, escrita em dois objetos distintos, é a mesma: o que se compara é o conteúdo")]
    public void RegrasDeMesmoConteudoEmObjetosDistintos_Iguais()
    {
        PredicadoDnf primeira = OptouPelasCotas(true);
        PredicadoDnf segunda = OptouPelasCotas(true);

        primeira.Equals(segunda).Should().BeFalse("a igualdade do predicado não compara o conteúdo");
        Iguais(Oferta((Cota with { RegraDeAplicabilidade = primeira }, 5)), Oferta((Cota with { RegraDeAplicabilidade = segunda }, 5))).Should().BeTrue();
    }

    [Fact(DisplayName = "Um código diferente, ou um a mais, diferencia as ofertas")]
    public void CodigosDiferentes_Diferentes()
    {
        Iguais(Oferta((Ampla, 10), (Cota, 5)), Oferta((Ampla, 10), (Cota with { Codigo = "LI_Q" }, 5))).Should().BeFalse();
        Iguais(Oferta((Ampla, 10), (Cota, 5)), Oferta((Ampla, 10))).Should().BeFalse();
    }

    [Fact(DisplayName = "A natureza legal diferente diferencia as ofertas: dela depende haver cota da lei")]
    public void NaturezaLegalDiferente_Diferentes()
    {
        ModalidadeNoCadastro afirmativa = Cota with { NaturezaLegal = NaturezaLegalModalidade.AcaoAfirmativa, RegraRemanejamento = null };

        Iguais(Oferta((Cota, 5)), Oferta((afirmativa, 5))).Should().BeFalse();
    }

    [Fact(DisplayName = "O conteúdo diferente da regra de aplicabilidade diferencia as ofertas")]
    public void RegraDeConteudoDiferente_Diferentes() =>
        Iguais(Oferta((Cota, 5)), Oferta((Cota with { RegraDeAplicabilidade = OptouPelasCotas(false) }, 5))).Should().BeFalse();

    /// <summary>Compara nos dois sentidos, que têm de concordar.</summary>
    private static bool Iguais(ConfiguracaoDistribuicaoVagas uma, ConfiguracaoDistribuicaoVagas outra)
    {
        bool iguais = DerivacoesDaOferta.TemAsMesmasModalidades(uma, outra);
        DerivacoesDaOferta.TemAsMesmasModalidades(outra, uma).Should().Be(iguais);
        return iguais;
    }

    private static PredicadoDnf OptouPelasCotas(bool optou) => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar(OpcaoPelasCotasDaLei.Dado, Operador.Igual, JsonSerializer.SerializeToElement(optou)).Value!)]).Value!;

    private static ConfiguracaoDistribuicaoVagas Oferta(params (ModalidadeNoCadastro Modalidade, int Vagas)[] modalidades) => Oferta(OfertaCursoDeTeste.Medicina, modalidades);

    private static ConfiguracaoDistribuicaoVagas Oferta(CopiaDaOfertaDeCurso curso, params (ModalidadeNoCadastro Modalidade, int Vagas)[] modalidades) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(), new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = modalidades.Sum(static m => m.Vagas),
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)),
            Modalidades = [.. modalidades.Select(static m => ModalidadeSelecionada.Criar(m.Modalidade, m.Vagas).Value!)],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = curso }).Value!;
}
