namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Monta o processo com inscrição própria e as modalidades ofertadas, cada uma com a regra de aplicabilidade que o teste declara.</summary>
internal static class ApoioDasModalidadesOfertadas
{
    /// <summary>O processo conforme, com as modalidades ofertadas no curso de Medicina.</summary>
    internal static ProcessoSeletivo ProcessoOfertando(params ModalidadeSelecionada[] modalidades) =>
        ProcessoOfertando([Oferta(modalidades, OfertaCursoDeTeste.Medicina)]);

    /// <summary>O processo conforme, com a primeira lista no curso de Medicina e a segunda no de Pedagogia.</summary>
    internal static ProcessoSeletivo ProcessoOfertandoEmDuasOfertas(ModalidadeSelecionada[] emMedicina, ModalidadeSelecionada[] emPedagogia) =>
        ProcessoOfertando([Oferta(emMedicina, OfertaCursoDeTeste.Medicina), Oferta(emPedagogia, OfertaCursoDeTeste.Pedagogia)]);

    internal static ConfiguracaoDistribuicaoVagas Oferta(ModalidadeSelecionada[] modalidades, CopiaDaOfertaDeCurso curso) =>
        Oferta(Guid.CreateVersion7(), modalidades, curso, 10 * modalidades.Length);

    internal static ConfiguracaoDistribuicaoVagas Oferta(Guid identificadorDoCurso, ModalidadeSelecionada[] modalidades, CopiaDaOfertaDeCurso curso, int vagasOfertadasBase,
        (string Codigo, string Rotulo)? grupoAreaEnem = null) =>
        ConfiguracaoDistribuicaoVagas.Criar(
            identificadorDoCurso,
            new DistribuicaoDeVagasDeclarada
            {
                VagasOfertadasBase = vagasOfertadasBase,
                PercentualDaReservaLegal = 1m,
                RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)),
                Modalidades = modalidades,
            },
            new DadosDaOfertaNoCadastro { OfertaCurso = curso, GrupoAreaEnem = grupoAreaEnem }).Value!;

    /// <summary>Define no processo uma oferta no curso de Medicina com as modalidades dadas.</summary>
    internal static void Ofertar(ProcessoSeletivo processo, params ModalidadeSelecionada[] modalidades) =>
        DefinirOfertas(processo, [Oferta(modalidades, OfertaCursoDeTeste.Medicina)]);

    internal static ModalidadeSelecionada Ampla() => Modalidade("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula);

    internal static ModalidadeSelecionada AcaoAfirmativa(string codigo, PredicadoDnf regra) =>
        Modalidade(codigo, NaturezaLegalModalidade.AcaoAfirmativa, regra);

    internal static ModalidadeSelecionada CotaDaLei(string codigo, PredicadoDnf regra) =>
        Modalidade(codigo, NaturezaLegalModalidade.CotaReservada, regra);

    internal static DadoColetado Booleano(string dado, int ordem) =>
        DadoColetadoDeTeste.Coletando(dado, ordem).ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao("SENSIVEL").Construir();

    /// <summary>A regra que vale quando todos os dados citados têm o valor indicado, na mesma cláusula.</summary>
    internal static PredicadoDnf Exige(params (string Dado, bool Valor)[] atomos) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([.. atomos.Select(static a => (0, Condicao(a.Dado, a.Valor)))]).Value!;

    /// <summary>A regra que vale quando todos os dados citados são verdadeiros.</summary>
    internal static PredicadoDnf ExigeTodos(params string[] dados) =>
        Exige([.. dados.Select(static dado => (dado, true))]);

    /// <summary>A regra que vale quando qualquer um dos dados citados é verdadeiro, cada um numa cláusula.</summary>
    internal static PredicadoDnf ExigeQualquer(params string[] dados) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([.. dados.Select(static (dado, clausula) => (clausula, Condicao(dado, true)))]).Value!;

    /// <summary>O catálogo de modalidades do teste com os nomes que o catálogo de dados dá aos dados citados.</summary>
    internal static DadosDeModalidade ComNomes(params (string Codigo, string Nome)[] nomes) =>
        new(
            DadosDeModalidadeDeTeste.DoCatalogo.Codigos,
            new Dictionary<string, string>(StringComparer.Ordinal),
            nomes.ToDictionary(static n => n.Codigo, static n => n.Nome, StringComparer.Ordinal));

    private static CondicaoDnf Condicao(string dado, bool valor) => CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!;

    internal static ModalidadeSelecionada Modalidade(string codigo, NaturezaLegalModalidade natureza, PredicadoDnf regra) =>
        ModalidadeSelecionada.Criar(
            ModalidadesNoCadastroDeTeste.Da(codigo, natureza, natureza == NaturezaLegalModalidade.Ampla ? ComposicaoVagasModalidade.RestanteDasVagasOfertadas : ComposicaoVagasModalidade.SuplementarAoTotal) with
            {
                RegraRemanejamento = RemanejamentoDa(natureza),
                RemanejamentoDestino = natureza == NaturezaLegalModalidade.AcaoAfirmativa ? "AC" : null,
                RegraDeAplicabilidade = regra,
                BaseLegal = "base legal",
            },
            10).Value!;

    private static RegraRemanejamentoModalidade? RemanejamentoDa(NaturezaLegalModalidade natureza) => natureza switch
    {
        NaturezaLegalModalidade.CotaReservada => RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento,
        NaturezaLegalModalidade.AcaoAfirmativa => RegraRemanejamentoModalidade.DestinoUnico,
        _ => null,
    };

    private static ProcessoSeletivo ProcessoOfertando(ConfiguracaoDistribuicaoVagas[] ofertas)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        DefinirOfertas(processo, ofertas);
        return processo;
    }

    private static void DefinirOfertas(ProcessoSeletivo processo, ConfiguracaoDistribuicaoVagas[] ofertas) =>
        processo.DefinirDistribuicaoVagas(ofertas, DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
}
