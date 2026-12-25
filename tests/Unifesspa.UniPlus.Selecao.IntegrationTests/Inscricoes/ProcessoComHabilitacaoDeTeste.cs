namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ProcessosDeInscricaoDeTeste;

/// <summary>
/// O processo com inscrição e habilitação por chamada, em que o grupo da família e o comprovante de renda só valem para
/// quem foi convocado em modalidade de baixa renda, e a chamada dele gravada pelas entidades do Ingresso. A variante com
/// pré-habilitação pergunta, numa chamada anterior, o que condiciona um documento da habilitação.
/// </summary>
internal static class ProcessoComHabilitacaoDeTeste
{
    internal const string FaseDaChamada = "fase_habilitacao";
    internal const string GrupoDaFamilia = "FAMILIA_NA_HABILITACAO";
    internal const string DocumentoDeTodos = "RG";
    internal const string DocumentoDaBaixaRenda = "COMPROVANTE_RENDA";
    internal const string DocumentoDeDuasFinalidades = "HISTORICO_ESCOLAR";
    internal const string DocumentoDoTrabalhadorRural = "DECLARACAO_RURAL";
    internal const string FaseDaPreHabilitacao = "fase_pre_habilitacao";

    internal const string PreHabilitacao = "PRE_HABILITACAO";
    internal const string DadoDoTrabalhadorRural = "TRABALHADOR_RURAL";
    private const string PerguntaFacultativa = "PESCADOR_ARTESANAL";
    internal const string DocumentoDaPerguntaFacultativa = "DECLARACAO_DE_PESCADOR";
    internal const string DocumentoDaAtividade = "COMPROVANTE_DE_ATIVIDADE";

    internal const string DocumentoDeQuemTemVinculo = "PEDIDO_DE_CANCELAMENTO";

    internal const string DadoDaModalidadeDaConvocacao = "MODALIDADE_CONVOCACAO";

    internal static readonly DateTimeOffset InicioDoEnvio = new(2026, 2, 2, 12, 0, 0, TimeSpan.Zero);
    internal static readonly DateTimeOffset FimDoEnvio = new(2026, 2, 10, 12, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset PublicacaoDaChamada = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
    internal static readonly string[] BaixaRenda = ["LB_EP", "LB_PCD", "LB_PPI", "LB_Q"];

    /// <summary>
    /// O catálogo em que a modalidade da convocação é conhecida a partir do resultado final, e o vínculo ativo de graduação, na
    /// habilitação, como no catálogo cadastrado.
    /// </summary>
    internal static CatalogoDosDadosCitados CatalogoComAModalidadeDaConvocacao { get; } = CadastrosDeTeste.ComOsDerivadosDoSistema with
    {
        FaseDoCatalogoPorDado = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DadoDaModalidadeDaConvocacao] = "RESULTADO_FINAL",
            [ExigenciasDoVinculoAtivo.CodigoDoDado] = "HABILITACAO",
        },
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

    internal static ProcessoSeletivo Montar(string nome, bool agrupaEtapas = false)
    {
        ProcessoSeletivo processo = Novo(nome);
        Guid fase = AcrescentarHabilitacao(processo, ordem: 2, agrupaEtapas);
        DefinirFormularioDaHabilitacao(processo, fase);
        DefinirDocumentos(processo, fase);
        return processo;
    }

    /// <summary>
    /// A habilitação em que o histórico escolar, pedido de todos, também comprova a escola pública de quem é da baixa renda: um
    /// arquivo só para as duas exigências.
    /// </summary>
    internal static ProcessoSeletivo MontarComArquivoUsadoDuasVezes(string nome)
    {
        ProcessoSeletivo processo = Novo(nome);
        Guid fase = AcrescentarHabilitacao(processo, ordem: 2);
        DefinirFormularioDaHabilitacao(processo, fase);
        DocumentoExigido indicada = Exigencia(fase, DocumentoDeDuasFinalidades, []);
        DocumentoExigido dependente = Exigencia(
            fase, DocumentoDeDuasFinalidades, [Condicao(DadoDaModalidadeDaConvocacao, Operador.AlgumDe, BaixaRenda)], arquivoDe: indicada);
        processo.DefinirDocumentosExigidos(
            [RegraDeComprovacao.CriarRegraDeDocumento(indicada, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(dependente, 1).Value!])
            .IsSuccess.Should().BeTrue();
        return processo;
    }

    /// <summary>A habilitação em que o único documento só se exige de quem tem vínculo ativo de graduação.</summary>
    internal static ProcessoSeletivo MontarComDocumentoDeQuemTemVinculo(string nome, bool obrigatorio = true)
    {
        ProcessoSeletivo processo = Novo(nome);
        Guid fase = AcrescentarHabilitacao(processo, ordem: 2);
        DefinirFormularioDaHabilitacao(processo, fase);
        DocumentoExigido pedido = Exigencia(
            fase, DocumentoDeQuemTemVinculo, [Condicao(ExigenciasDoVinculoAtivo.CodigoDoDado, Operador.Igual, true)], obrigatorio);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(pedido, 0).Value!]).IsSuccess.Should().BeTrue();
        return processo;
    }

    internal static ProcessoSeletivo MontarComPreHabilitacao(string nome)
    {
        ProcessoSeletivo processo = Novo(nome);
        Guid anterior = AcrescentarPreHabilitacao(processo);
        Guid fase = AcrescentarHabilitacao(processo, ordem: 3);
        DefinirFormularioDaPreHabilitacao(processo, anterior);
        DefinirFormularioDaHabilitacao(processo, fase);
        DefinirDocumentos(processo, fase, DocumentoDoTrabalhadorRural);
        return processo;
    }

    /// <summary>
    /// A habilitação com um grupo em que basta um documento: um exigido de todos e outro condicionado à resposta da
    /// pré-habilitação.
    /// </summary>
    internal static ProcessoSeletivo MontarComGrupoQueAguardaDado(string nome, bool alternativaObrigatoria)
    {
        ProcessoSeletivo processo = Novo(nome);
        Guid anterior = AcrescentarPreHabilitacao(processo);
        Guid fase = AcrescentarHabilitacao(processo, ordem: 3);
        DefinirFormularioDaPreHabilitacao(processo, anterior);
        DefinirFormularioDaHabilitacao(processo, fase);
        DefinirGrupoDeDocumentos(processo, fase, alternativaObrigatoria);
        return processo;
    }

    private static void DefinirGrupoDeDocumentos(ProcessoSeletivo processo, Guid fase, bool alternativaObrigatoria)
    {
        DocumentoExigido deTodos = Exigencia(fase, DocumentoDaAtividade, []);
        DocumentoExigido doTrabalhadorRural = Exigencia(fase, DocumentoDoTrabalhadorRural,
            [Condicao(DadoDoTrabalhadorRural, Operador.Igual, true)], alternativaObrigatoria);
        RegraDeComprovacao aoMenosUm = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [],
        [
            RegraDeComprovacao.CriarRegraDeDocumento(deTodos, 0).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(doTrabalhadorRural, 1).Value!,
        ]).Value!;
        processo.DefinirDocumentosExigidos([aoMenosUm]).IsSuccess.Should().BeTrue();
    }

    internal static ProcessoSeletivo Novo(string nome, params DadoColetado[] perguntas) =>
        NovoProcessoDeInscricao(nome, camposAdicionais: perguntas, modalidades: ModalidadesDaOferta());

    internal static ModalidadeSelecionada[] ModalidadesDaOferta() => [Ampla(), .. BaixaRenda.Select(Reservada)];

    /// <summary>A resposta afirmativa ao trabalho rural, guardada como enviada na convocação da pré-habilitação.</summary>
    internal static async Task GuardarNaPreHabilitacaoAsync(UniPlusDbContext db, Guid inscricaoId, Guid convocacaoId)
    {
        PreenchimentoDoFormularioRecord preenchimento = EnviadoNaPreHabilitacao(inscricaoId, convocacaoId);
        db.PreenchimentosDoFormulario.Add(preenchimento);
        db.RespostasDaInscricao.Add(new RespostaDaInscricaoRecord
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricaoId,
            PreenchimentoId = preenchimento.Id,
            DadoCodigo = DadoDoTrabalhadorRural,
            Origem = OrigemDaResposta.Informada,
            Tipo = TipoDoValorDeResposta.SimOuNao,
            ValorSimOuNao = true,
        });
        await db.SaveChangesAsync();
    }

    private static PreenchimentoDoFormularioRecord EnviadoNaPreHabilitacao(Guid inscricaoId, Guid convocacaoId) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricaoId,
        FormularioCodigo = PreHabilitacao,
        FaseChave = FaseDaPreHabilitacao,
        VersaoConfiguracaoId = Guid.CreateVersion7(),
        Motivo = MotivoDoPreenchimento.Formulario,
        ConvocacaoId = convocacaoId,
        ModalidadeCodigo = "AC",
        ModalidadeNome = "Ampla concorrência",
        Situacao = SituacaoDoPreenchimento.Enviado,
        EnviadoEm = InicioDoEnvio,
        CreatedAt = InicioDoEnvio,
    };

    /// <summary>
    /// Grava a chamada da habilitação, ou da fase dada, com uma convocação por inscrição, todas na modalidade dada, e
    /// devolve os identificadores das convocações na ordem das inscrições.
    /// </summary>
    internal static async Task<IReadOnlyList<Guid>> ConvocarAsync(
        UniPlusDbContext db, ProcessoSeletivo processo, string modalidade, IReadOnlyList<Guid> inscricoes,
        string faseChave = FaseDaChamada, int numero = 1)
    {
        Guid versao = await db.Set<VersaoConfiguracao>().Where(v => v.ProcessoSeletivoId == processo.Id)
            .OrderByDescending(static v => v.NumeroVersao).Select(static v => v.Id).FirstAsync();
        Guid oferta = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;
        return await GravarChamadaAsync(
            db, NovaChamada(processo.Id, versao, faseChave, numero), () => Grupo(oferta, modalidade), inscricoes);
    }

    internal static Chamada NovaChamada(Guid processoId, Guid versaoId, string faseChave, int numero) =>
        Chamada.Criar(processoId, ChaveLocal.Criar(faseChave).Value!, versaoId, numero,
            InicioDoEnvio, FimDoEnvio, PublicacaoDaChamada).Value!;

    /// <summary>Grava a chamada com uma convocação por inscrição, cada uma com o seu grupo de origem.</summary>
    internal static async Task<IReadOnlyList<Guid>> GravarChamadaAsync(
        UniPlusDbContext db, Chamada chamada, Func<GrupoDeVagasDeOrigem> grupo, IReadOnlyList<Guid> inscricoes)
    {
        List<Guid> convocacoes = [.. inscricoes.Select((inscricao, indice) =>
            chamada.Convocar(inscricao, indice + 1, grupo(), TipoDaConvocacao.Vaga).Id)];
        db.Set<Chamada>().Add(chamada);
        await db.SaveChangesAsync();
        return convocacoes;
    }

    internal static GrupoDeVagasDeOrigem Grupo(Guid ofertaCursoId, string modalidade) => new(
        ofertaCursoId,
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

    internal static Guid AcrescentarHabilitacao(ProcessoSeletivo processo, int ordem, bool agrupaEtapas = false) => AcrescentarFase(
        processo, FaseDaChamada, FormulariosDoProcessoDeTeste.Habilitacao,
        new DecisoesDeCronogramaDaFase(ordem, Inicio: InicioDoEnvio, Fim: FimDoEnvio, UnidadeResponsavel: UnidadesDeTeste.Cga), agrupaEtapas);

    private static Guid AcrescentarPreHabilitacao(ProcessoSeletivo processo) => AcrescentarFase(
        processo, FaseDaPreHabilitacao, PreHabilitacao,
        new DecisoesDeCronogramaDaFase(2, Inicio: PublicacaoDaChamada, Fim: InicioDoEnvio, UnidadeResponsavel: UnidadesDeTeste.Cga));

    private static Guid AcrescentarFase(ProcessoSeletivo processo, string chave, string tipo, DecisoesDeCronogramaDaFase decisoes,
        bool agrupaEtapas = false)
    {
        FaseCronograma fase = FaseCronograma.Criar(
            ChaveLocal.Criar(chave).Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), tipo, OrigemDataFase.NoEdital,
                agrupaEtapas, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            decisoes,
            new PublicacoesDaFase([], null),
            bancasRequeridas: []).Value!;
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, fase], [], new([])).IsSuccess.Should().BeTrue();
        return fase.Id;
    }

    private static void DefinirFormularioDaPreHabilitacao(ProcessoSeletivo processo, Guid fase)
    {
        processo.DefinirFormularioSemConjuntoBasico(PreHabilitacao, fase, obrigatorio: true);
        DadoColetado trabalhoRural = DadoColetadoDeTeste.Coletando(DadoDoTrabalhadorRural, 0)
            .ComRotulo("Você é trabalhador rural?")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .NaSecao(FormularioDeTeste.Secao)
            .Construir();
        DadoColetado pesca = DadoColetadoDeTeste.Coletando(PerguntaFacultativa, 1)
            .ComRotulo("Você é pescador artesanal?")
            .ComObrigatoriedade(Obrigatoriedade.Nunca)
            .NaSecao(FormularioDeTeste.Secao)
            .Construir();
        processo.DefinirDadosColetados(
            FormulariosDoProcessoDeTeste.Codigo(PreHabilitacao), [trabalhoRural, pesca], CatalogoComAModalidadeDaConvocacao)
            .IsSuccess.Should().BeTrue();
    }

    internal static void DefinirFormularioDaHabilitacao(ProcessoSeletivo processo, Guid fase, GrupoColetado? familia = null)
    {
        processo.DefinirFormularioSemConjuntoBasico(FormulariosDoProcessoDeTeste.Habilitacao, fase, obrigatorio: true);
        Result definidos = processo.DefinirDadosColetados(
            FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Habilitacao), [], CatalogoComAModalidadeDaConvocacao, [familia ?? FamiliaSoNaBaixaRenda()]);
        definidos.IsSuccess.Should().BeTrue(string.Join(" | ", definidos.Errors.Select(static e => $"{e.Field}: {e.Error.Message}").Append(definidos.Error?.Message)));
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

    /// <summary>Os documentos da habilitação; o do trabalhador rural só entra quando o cenário o pede.</summary>
    internal static void DefinirDocumentos(ProcessoSeletivo processo, Guid fase, string? documentoDoTrabalhadorRural = null)
    {
        CondicaoGatilho naBaixaRenda = Condicao(DadoDaModalidadeDaConvocacao, Operador.AlgumDe, BaixaRenda);
        List<DocumentoExigido> exigencias = [Exigencia(fase, DocumentoDeTodos, []), Exigencia(fase, DocumentoDaBaixaRenda, [naBaixaRenda])];
        if (documentoDoTrabalhadorRural is not null)
        {
            exigencias.Add(Exigencia(fase, documentoDoTrabalhadorRural, [Condicao(DadoDoTrabalhadorRural, Operador.Igual, true)]));
            exigencias.Add(Exigencia(fase, DocumentoDaPerguntaFacultativa, [Condicao(PerguntaFacultativa, Operador.Igual, true)]));
        }

        processo.DefinirDocumentosExigidos(
            [.. exigencias.Select(static (exigencia, ordem) => RegraDeComprovacao.CriarRegraDeDocumento(exigencia, ordem).Value!)])
            .IsSuccess.Should().BeTrue();
    }

    internal static CondicaoGatilho Condicao(string dado, Operador operador, object valor, int clausula = 0) =>
        CondicaoGatilho.Criar(clausula, dado, operador, JsonSerializer.SerializeToElement(valor)).Value!;

    internal static DocumentoExigido Exigencia(
        Guid fase, string tipo, IReadOnlyList<CondicaoGatilho> gatilho, bool obrigatorio = true, DocumentoExigido? arquivoDe = null,
        Guid? etapaId = null) =>
        DocumentoExigido.Criar(
            ChaveLocal.Criar("exigencia_" + tipo.ToLowerInvariant() + (arquivoDe is null ? string.Empty : "_pelo_mesmo_arquivo")).Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(arquivoDe?.TipoDocumentoOrigemId ?? Guid.CreateVersion7(), tipo, $"Documento {tipo}", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(fase, etapaId, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Habilitacao)),
                new AplicabilidadeDaExigencia(gatilho.Count == 0 ? Aplicabilidade.Geral : Aplicabilidade.Condicional, [.. gatilho]),
                new IndeferimentoDoDocumento(obrigatorio, null, [DocumentoExigidoBaseLegal.Criar("Res. Unifesspa 532/2021, art. 12", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!]),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!),
                null, arquivoDe?.Chave)).Value!;
}
