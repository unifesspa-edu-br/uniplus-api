namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;

/// <summary>
/// O processo publicado cuja habilitação, conduzida pelo CGA, é organizada em chamadas e publica um resultado preliminar consolidado, e as
/// chamadas dele. Os períodos são de 2026 e já terminaram.
/// </summary>
internal static class ProcessoComResultadoConsolidadoDeTeste
{
    internal const string Ato = "RESULTADO_DA_HABILITACAO";
    private const string FormularioDoRecurso = "RECURSO_DA_HABILITACAO";

    internal static async Task<ProcessoSeletivo> PublicarAsync(UniPlusDbContext db, string nome, IReadOnlyList<string>? assinantes = null)
    {
        ProcessoSeletivo processo = Novo(nome);
        FaseCronograma habilitacao = Habilitacao(assinantes);
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, habilitacao], [], new([])).IsSuccess.Should().BeTrue();
        DefinirFormularioDaHabilitacao(processo, habilitacao.Id);
        processo.DefinirFormularioSemConjuntoBasico(FormularioDoRecurso, habilitacao.Id, obrigatorio: false);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(Exigencia(habilitacao.Id, DocumentoDeTodos, []), 0).Value!])
            .IsSuccess.Should().BeTrue();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo,
            relogio: CenarioDeInscricaoPublicada.DentroDoPeriodo, catalogo: CatalogoComAModalidadeDaConvocacao,
            dadosCalculados: ProcessoComFamiliaNaHabilitacaoDeTeste.DadosCalculadosComAMaioridade);
        await RegistrarAtoDeAberturaAsync(db, processo.Id);
        return processo;
    }

    /// <summary>O registro do ato que criou a versão: a publicação do resultado copia dele os identificadores do processo.</summary>
    private static async Task RegistrarAtoDeAberturaAsync(UniPlusDbContext db, Guid processoId)
    {
        Guid abertura = await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId).Select(static v => v.AtoCriadorId).SingleAsync();
        DocumentoAPublicar edital = DocumentoAPublicar.IniciarPendente(
            processoId, FinalidadeDoDocumento.DocumentoDeAto, "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(edital).Confirmar(1024, new string('d', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        db.DocumentosAPublicar.Add(edital);
        NovoAtoDoProcesso declaracao = AtoDoProcessoDeTeste.Declaracao(processoId, edital.Id, anexo: null) with { AtoId = abertura };
        db.AtosDoProcesso.Add(AtoDoProcesso.Registrar(declaracao, DateTimeOffset.UnixEpoch).Value!);
        await db.SaveChangesAsync();
    }

    /// <summary>Grava uma chamada da habilitação, sem convocados, que segue a única versão do processo.</summary>
    internal static async Task<Chamada> ChamarAsync(UniPlusDbContext db, Guid processoId, int numero, bool excluida = false)
    {
        Guid versao = await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId).Select(static v => v.Id).SingleAsync();
        Chamada chamada = NovaChamada(processoId, versao, FaseDaChamada, numero);
        if (excluida)
        {
            chamada.MarkAsDeleted("teste", FimDoEnvio);
        }

        db.Set<Chamada>().Add(chamada);
        await db.SaveChangesAsync();
        return chamada;
    }

    private static FaseCronograma Habilitacao(IReadOnlyList<string>? assinantes)
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(Ato, PapelDaPublicacaoPrevista.Preliminar);
        return FaseCronograma.Criar(
            ChaveLocal.Criar(FaseDaChamada).Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HABILITACAO", OrigemDataFase.NoEdital,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(2, Inicio: InicioDoEnvio, Fim: FimDoEnvio, UnidadeResponsavel: UnidadesDeTeste.Cga),
            new PublicacoesDaFase(
                [preliminar, ProdutoDaFase.Criar(Ato, PapelDaPublicacaoPrevista.Definitivo)], Recurso(preliminar.Id),
                [TipoMotivoDeDecisao.AnaliseDocumental.Codigo()]),
            bancasRequeridas: [BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental), BancasDeTeste.DeRecursosDaFase()], assinantes: assinantes).Value!;
    }

    private static RegraRecursoFase Recurso(Guid preliminarId) => RegraRecursoFase.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('d', 64)),
        ParametrosDoRecursoDeTeste.Declarados() with
        {
            FormaDeAberturaDoRecurso = FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado.Codigo(),
            FormularioCodigo = FormularioDoRecurso,
        },
        preliminarId,
        ProcedimentosDeRecurso.De([ProcedimentoDeRecursoDeclarado.De(
            TipoMotivoDeDecisao.AnaliseDocumental, alvo: null,
            ReferenciaRegra.De(RegraDeProcedimentoDoRecurso.Recorrecao.Codigo(), "v1", new string('a', 64)))])).Value!;
}
