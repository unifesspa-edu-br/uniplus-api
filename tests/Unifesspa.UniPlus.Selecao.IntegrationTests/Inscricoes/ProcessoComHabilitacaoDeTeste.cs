namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ProcessosDeInscricaoDeTeste;

/// <summary>
/// O processo com inscrição e habilitação por chamada, em que o grupo da família e o comprovante de renda só valem para
/// quem foi convocado em modalidade de baixa renda, e a chamada dele gravada pelas entidades do Ingresso.
/// </summary>
internal static class ProcessoComHabilitacaoDeTeste
{
    internal const string FaseDaChamada = "fase_habilitacao";
    internal const string GrupoDaFamilia = "FAMILIA_NA_HABILITACAO";
    internal const string DocumentoDeTodos = "RG";
    internal const string DocumentoDaBaixaRenda = "COMPROVANTE_RENDA";

    private const string DadoDaModalidadeDaConvocacao = "MODALIDADE_CONVOCACAO";

    internal static readonly DateTimeOffset InicioDoEnvio = new(2026, 2, 2, 12, 0, 0, TimeSpan.Zero);
    internal static readonly DateTimeOffset FimDoEnvio = new(2026, 2, 10, 12, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset PublicacaoDaChamada = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly string[] BaixaRenda = ["LB_EP", "LB_PCD", "LB_PPI", "LB_Q"];
    private static int _protocolos = 50_000;

    /// <summary>O catálogo em que a modalidade da convocação é conhecida a partir do resultado final, como no catálogo cadastrado.</summary>
    internal static CatalogoDosDadosCitados CatalogoComAModalidadeDaConvocacao { get; } = CadastrosDeTeste.ComOsDerivadosDoSistema with
    {
        FaseDoCatalogoPorDado = new Dictionary<string, string>(StringComparer.Ordinal) { [DadoDaModalidadeDaConvocacao] = "RESULTADO_FINAL" },
    };

    // A publicação congela todo dado calculado que o catálogo tem; o cenário acrescenta a modalidade da convocação.
    internal static IReadOnlyDictionary<string, DadoDerivadoCongelado> DadosCalculadosComAModalidadeDaConvocacao { get; } =
        new Dictionary<string, DadoDerivadoCongelado>(DadosDerivadosCongeladosDeTeste.Padrao, StringComparer.Ordinal)
        {
            [DadoDaModalidadeDaConvocacao] = DadosDerivadosCongeladosDeTeste.Padrao["MODALIDADE"] with
            {
                Codigo = DadoDaModalidadeDaConvocacao,
                Nome = "Modalidade da convocação",
                Cardinalidade = QuantidadeDeValores.ValorUnico,
            },
        };

    internal static ProcessoSeletivo Montar(string nome)
    {
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nome, modalidades: [Ampla(), .. BaixaRenda.Select(Reservada)]);
        Guid fase = AcrescentarHabilitacao(processo);
        DefinirFormularioDaHabilitacao(processo, fase);
        DefinirDocumentos(processo, fase);
        return processo;
    }

    /// <summary>
    /// Grava a chamada da habilitação com uma convocação por inscrição, todas na modalidade dada, e devolve os
    /// identificadores das convocações na ordem das inscrições.
    /// </summary>
    internal static async Task<IReadOnlyList<Guid>> ConvocarAsync(
        UniPlusDbContext db, ProcessoSeletivo processo, string modalidade, IReadOnlyList<Guid> inscricoes)
    {
        Guid versao = await db.Set<VersaoConfiguracao>().Where(v => v.ProcessoSeletivoId == processo.Id).Select(static v => v.Id).SingleAsync();
        Chamada chamada = Chamada.Criar(processo.Id, ChaveLocal.Criar(FaseDaChamada).Value!, versao, 1,
            PeriodoDeEnvio.Criar(InicioDoEnvio, FimDoEnvio).Value!, PublicacaoDaChamada).Value!;
        List<Guid> convocacoes = [.. inscricoes.Select((inscricao, indice) =>
            chamada.Convocar(inscricao, Protocolo(), indice + 1, Grupo(processo, modalidade)).Value!.Id)];
        db.Set<Chamada>().Add(chamada);
        await db.SaveChangesAsync();
        return convocacoes;
    }

    private static ProtocoloConvocacao Protocolo() =>
        ProtocoloConvocacao.Gerar(1, Interlocked.Increment(ref _protocolos), new RelogioFixo(PublicacaoDaChamada));

    private static GrupoDeVagasDeOrigem Grupo(ProcessoSeletivo processo, string modalidade) => new(
        processo.DistribuicaoVagas.Single().OfertaCursoOrigemId,
        OfertaCursoDeTeste.Medicina,
        new ModalidadeDaConvocacao(modalidade, $"Modalidade {modalidade}"));

    private static ModalidadeSelecionada Ampla() => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with
        {
            Descricao = "Ampla concorrência",
            RegraRemanejamento = null,
            RegraDeAplicabilidade = PredicadoDnf.SemClausula,
            BaseLegal = "Res. Unifesspa 532/2021",
        },
        32).Value!;

    private static ModalidadeSelecionada Reservada(string codigo) => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RetiradaDeOutraModalidade) with
        {
            Descricao = $"Modalidade {codigo}",
            ComposicaoOrigemCodigo = "AC",
            RegraRemanejamento = null,
            RegraDeAplicabilidade = PredicadoDnf.SemClausula,
            BaseLegal = "Res. Unifesspa 532/2021",
        },
        2).Value!;

    private static Guid AcrescentarHabilitacao(ProcessoSeletivo processo)
    {
        FaseCronograma habilitacao = FaseCronograma.Criar(
            ChaveLocal.Criar(FaseDaChamada).Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), FormulariosDoProcessoDeTeste.Habilitacao, OrigemDataFase.NoEdital,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(2, Inicio: InicioDoEnvio, Fim: FimDoEnvio, UnidadeResponsavel: UnidadesDeTeste.Cga),
            new PublicacoesDaFase([], null),
            bancasRequeridas: []).Value!;
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, habilitacao], [], new([])).IsSuccess.Should().BeTrue();
        return habilitacao.Id;
    }

    private static void DefinirFormularioDaHabilitacao(ProcessoSeletivo processo, Guid fase)
    {
        processo.DefinirFormularioSemConjuntoBasico(FormulariosDoProcessoDeTeste.Habilitacao, fase, obrigatorio: true);
        processo.DefinirDadosColetados(
            FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Habilitacao), [], CatalogoComAModalidadeDaConvocacao, [FamiliaSoNaBaixaRenda()])
            .IsSuccess.Should().BeTrue();
    }

    private static GrupoColetado FamiliaSoNaBaixaRenda() => GrupoColetadoDeTeste.Agrupando(GrupoDaFamilia, 0)
        .ComOcorrencias(1, 10)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ExibidoQuando(ExibicaoDeTeste.Quando(DadoDaModalidadeDaConvocacao, Operador.AlgumDe, BaixaRenda))
        .ComCampos(DadoColetadoDeTeste.Coletando("RENDA_DO_MEMBRO", 0)
            .ComRotulo("Renda do membro da família")
            .DeTexto("LIVRE")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComClassificacao("PESSOAL")
            .Construir())
        .Construir();

    private static void DefinirDocumentos(ProcessoSeletivo processo, Guid fase)
    {
        CondicaoGatilho naBaixaRenda = CondicaoGatilho.Criar(0, DadoDaModalidadeDaConvocacao, Operador.AlgumDe, JsonSerializer.SerializeToElement(BaixaRenda)).Value!;
        processo.DefinirDocumentosExigidos(
            [
                RegraDeComprovacao.CriarRegraDeDocumento(Exigencia(fase, DocumentoDeTodos, []), 0).Value!,
                RegraDeComprovacao.CriarRegraDeDocumento(Exigencia(fase, DocumentoDaBaixaRenda, [naBaixaRenda]), 1).Value!,
            ]).IsSuccess.Should().BeTrue();
    }

    private static DocumentoExigido Exigencia(Guid fase, string tipo, IReadOnlyList<CondicaoGatilho> gatilho) =>
        DocumentoExigido.Criar(
            ChaveLocal.Criar("exigencia_" + tipo.ToLowerInvariant()).Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), tipo, $"Documento {tipo}", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(fase, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Habilitacao)),
                new AplicabilidadeDaExigencia(gatilho.Count == 0 ? Aplicabilidade.Geral : Aplicabilidade.Condicional, [.. gatilho]),
                new IndeferimentoDoDocumento(true, null, [DocumentoExigidoBaseLegal.Criar("Res. Unifesspa 532/2021, art. 12", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!]),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!),
                null)).Value!;
}
